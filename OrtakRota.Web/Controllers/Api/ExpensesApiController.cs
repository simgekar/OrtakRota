using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Web.Data;
using OrtakRota.Web.Dtos;
using OrtakRota.Web.Models;
using OrtakRota.Web.Services;

namespace OrtakRota.Web.Controllers.Api;

// Ortak bütçe: harcamalar, bölüşüm ve kişi başı borç özeti
[ApiController]
[Route("api")]
[Authorize]
[Produces("application/json")]
[Tags("Bütçe ve Harcamalar")]
public class ExpensesApiController : ControllerBase
{
    private static readonly CultureInfo TurkishCulture = new("tr-TR");

    private readonly AppDbContext _db;
    private readonly TripAccessService _access;
    private readonly TripNotifier _notifier;
    private readonly ILogger<ExpensesApiController> _logger;

    public ExpensesApiController(AppDbContext db, TripAccessService access, TripNotifier notifier,
        ILogger<ExpensesApiController> logger)
    {
        _db = db;
        _access = access;
        _notifier = notifier;
        _logger = logger;
    }

    // GET: api/trips/5/expenses — en yeni tarihli harcama en üstte
    [HttpGet("trips/{tripId:int}/expenses")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ExpenseDto>>> GetByTrip(int tripId)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanViewAsync(tripId, User))
            return Forbid();

        var expenses = await QueryExpenses()
            .Where(e => e.TripId == tripId)
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.CreatedAt)
            .ToListAsync();

        var role = await _access.GetRoleAsync(tripId, User);
        expenses.ForEach(e => Finish(e, role));
        return Ok(expenses);
    }

    // GET: api/expenses/7
    [HttpGet("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> GetById(int id)
    {
        var expense = await QueryExpenses().FirstOrDefaultAsync(e => e.Id == id);
        if (expense is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });
        if (!await _access.CanViewAsync(expense.TripId, User))
            return Forbid();

        Finish(expense, await _access.GetRoleAsync(expense.TripId, User));
        return Ok(expense);
    }

    // POST: api/trips/5/expenses — Kurucu ve Düzenleyici harcama ekleyebilir
    [HttpPost("trips/{tripId:int}/expenses")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> Create(int tripId, ExpenseSaveDto dto)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanEditAsync(tripId, User))
            return Forbid();

        var expense = new Expense { TripId = tripId };
        if (!await ApplyAsync(expense, dto))
            return ValidationProblem(ModelState);

        _db.Expenses.Add(expense);
        await _db.SaveChangesAsync();
        await _notifier.ExpenseChangedAsync(tripId,
            $"\"{expense.Description}\" harcamasını ekledi ({expense.Amount.ToString("N2", TurkishCulture)} ₺)", User);

        var created = await QueryExpenses().FirstAsync(e => e.Id == expense.Id);
        Finish(created, await _access.GetRoleAsync(tripId, User));
        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, created);
    }

    // PUT: api/expenses/7 — harcamayı ödeyen kişi ya da Kurucu düzenleyebilir
    [HttpPut("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> Update(int id, ExpenseSaveDto dto)
    {
        var expense = await _db.Expenses.Include(e => e.Shares).FirstOrDefaultAsync(e => e.Id == id);
        if (expense is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });
        if (!await CanChangeAsync(expense.TripId, expense.PaidById))
            return Forbid();

        if (!await ApplyAsync(expense, dto))
            return ValidationProblem(ModelState);

        await _db.SaveChangesAsync();
        await _notifier.ExpenseChangedAsync(expense.TripId, $"\"{expense.Description}\" harcamasını güncelledi", User);

        var updated = await QueryExpenses().FirstAsync(e => e.Id == expense.Id);
        Finish(updated, await _access.GetRoleAsync(expense.TripId, User));
        return Ok(updated);
    }

    // DELETE: api/expenses/7 — harcamayı ödeyen kişi ya da Kurucu silebilir
    [HttpDelete("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var expense = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        if (expense is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });
        if (!await CanChangeAsync(expense.TripId, expense.PaidById))
            return Forbid();

        _db.Expenses.Remove(expense); // paylar cascade ile silinir
        await _db.SaveChangesAsync();
        await _notifier.ExpenseChangedAsync(expense.TripId, $"\"{expense.Description}\" harcamasını sildi", User);

        return NoContent();
    }

    // GET: api/trips/5/expenses/summary — toplam, kişi başı bakiye ve hesaplaşma listesi
    [HttpGet("trips/{tripId:int}/expenses/summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseSummaryDto>> Summary(int tripId)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanViewAsync(tripId, User))
            return Forbid();

        var paid = await _db.Expenses
            .Where(e => e.TripId == tripId)
            .GroupBy(e => e.PaidById)
            .Select(g => new { UserId = g.Key, Total = g.Sum(e => e.Amount) })
            .ToDictionaryAsync(x => x.UserId, x => x.Total);

        var owed = await _db.ExpenseShares
            .Where(s => s.Expense.TripId == tripId)
            .GroupBy(s => s.UserId)
            .Select(g => new { UserId = g.Key, Total = g.Sum(s => s.ShareAmount) })
            .ToDictionaryAsync(x => x.UserId, x => x.Total);

        // Gezinin üyeleri + geziden ayrılmış ama harcaması ya da payı kalan kişiler
        var memberIds = await _db.TripMembers
            .Where(m => m.TripId == tripId)
            .Select(m => m.UserId)
            .ToListAsync();
        var userIds = memberIds.Union(paid.Keys).Union(owed.Keys).ToList();
        var names = await _db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        var members = userIds
            .Select(id => new MemberBalanceDto
            {
                UserId = id,
                FullName = names.GetValueOrDefault(id, "Ayrılan üye"),
                Paid = paid.GetValueOrDefault(id),
                Owed = owed.GetValueOrDefault(id),
                Balance = paid.GetValueOrDefault(id) - owed.GetValueOrDefault(id)
            })
            .OrderByDescending(m => m.Balance)
            .ThenBy(m => m.FullName)
            .ToList();

        // Payların toplamı harcama tutarına her zaman eşit olduğu için bakiyeler toplamı 0'dır.
        // Yine de dışarıdan bozulmuş bir kayıt yüzünden Settle hata verirse sayfa çökmesin:
        // bakiyeler gösterilir, hesaplaşma listesi boş döner ve durum günlüğe yazılır.
        List<SettlementDto> settlements;
        try
        {
            settlements = ExpenseCalculator.Settle(members);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "{TripId} numaralı gezinin bakiyeleri dengesiz; hesaplaşma listesi boş döndü.", tripId);
            settlements = new List<SettlementDto>();
        }

        return Ok(new ExpenseSummaryDto
        {
            TripId = tripId,
            TotalAmount = paid.Values.Sum(),
            ExpenseCount = await _db.Expenses.CountAsync(e => e.TripId == tripId),
            Members = members,
            Settlements = settlements
        });
    }

    // Formdan gelen veriyi harcamaya uygular; hata varsa ModelState'e yazar ve false döner
    private async Task<bool> ApplyAsync(Expense expense, ExpenseSaveDto dto)
    {
        var memberIds = await _db.TripMembers
            .Where(m => m.TripId == expense.TripId)
            .Select(m => m.UserId)
            .ToListAsync();

        var paidById = string.IsNullOrWhiteSpace(dto.PaidById) ? TripAccessService.GetUserId(User) : dto.PaidById;
        if (!memberIds.Contains(paidById))
            ModelState.AddModelError(nameof(dto.PaidById), "Ödeyen kişi gezinin üyesi olmalıdır.");

        Dictionary<string, decimal> shares;
        if (dto.SplitMode == "custom")
        {
            if (dto.Shares!.Any(s => !memberIds.Contains(s.UserId)))
                ModelState.AddModelError(nameof(dto.Shares), "Paylardaki herkes gezinin üyesi olmalıdır.");
            shares = dto.Shares!.ToDictionary(s => s.UserId, s => s.Amount!.Value);
        }
        else
        {
            var participants = dto.ParticipantIds!.Distinct().ToList();
            if (participants.Any(id => !memberIds.Contains(id)))
                ModelState.AddModelError(nameof(dto.ParticipantIds), "Harcamayı paylaşan herkes gezinin üyesi olmalıdır.");
            shares = ExpenseCalculator.SplitEqually(dto.Amount!.Value, participants);
        }

        if (!ModelState.IsValid)
            return false;

        expense.Description = dto.Description.Trim();
        expense.Amount = dto.Amount!.Value;
        expense.Date = dto.Date!.Value;
        expense.PaidById = paidById;

        // Paylar her kayıtta baştan yazılır
        expense.Shares.Clear();
        foreach (var (userId, amount) in shares.Where(s => s.Value > 0))
            expense.Shares.Add(new ExpenseShare { UserId = userId, ShareAmount = amount });

        return true;
    }

    // Kurucu ve Admin her harcamayı, Düzenleyici yalnızca kendi ödediğini değiştirebilir
    private async Task<bool> CanChangeAsync(int tripId, string paidById)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        return CanChange(role, paidById);
    }

    private bool CanChange(TripRole? role, string paidById) =>
        TripAccessService.IsAdmin(User)
        || role == TripRole.Owner
        || (role == TripRole.Editor && paidById == TripAccessService.GetUserId(User));

    private void Finish(ExpenseDto expense, TripRole? role)
    {
        expense.CanEdit = CanChange(role, expense.PaidById);

        // Paylar arasında en fazla 1 kuruş fark varsa eşit bölüşüm sayılır
        expense.SplitMode = expense.Shares.Count > 0
            && expense.Shares.Max(s => s.ShareAmount) - expense.Shares.Min(s => s.ShareAmount) <= 0.01m
            ? "equal"
            : "custom";
    }

    private IQueryable<ExpenseDto> QueryExpenses() =>
        _db.Expenses
            .AsNoTracking()
            .Select(e => new ExpenseDto
            {
                Id = e.Id,
                TripId = e.TripId,
                Description = e.Description,
                Amount = e.Amount,
                Date = e.Date,
                PaidById = e.PaidById,
                PaidByName = e.PaidBy.FullName,
                CreatedAt = e.CreatedAt,
                Shares = e.Shares
                    .OrderBy(s => s.User.FullName)
                    .Select(s => new ExpenseShareDto
                    {
                        UserId = s.UserId,
                        FullName = s.User.FullName,
                        ShareAmount = s.ShareAmount
                    })
                    .ToList()
            });
}
