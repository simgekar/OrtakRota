using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Dtos;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Controllers;

// Ortak harcamalar ve kişi başı borç hesabı
[ApiController]
[Route("api")]
[Produces("application/json")]
[Authorize]
public class ExpensesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;

    public ExpensesController(AppDbContext db, TripAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Gezinin harcamaları, payları ile</summary>
    /// <remarks>GET: api/trips/5/expenses  — en yeni tarihli harcama en üstte</remarks>
    [HttpGet("trips/{tripId:int}/expenses")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ExpenseDto>>> GetByTrip(int tripId)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });

        var expenses = await QueryExpenses()
            .Where(e => e.TripId == tripId)
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.CreatedAt)
            .ToListAsync();

        expenses.ForEach(e => e.CanEdit = CanEdit(e.PaidById, role.Value));
        return Ok(expenses);
    }

    /// <summary>Tek bir harcama ve payları</summary>
    /// <remarks>GET: api/expenses/7</remarks>
    [HttpGet("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> GetById(int id)
    {
        var expense = await LoadAsync(id);
        if (expense is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });

        return Ok(expense);
    }

    /// <summary>Harcama ekler: eşit ya da kişi kişi bölüşüm (Kurucu / Düzenleyici)</summary>
    /// <remarks>POST: api/trips/5/expenses  (Kurucu ve Düzenleyici)</remarks>
    [HttpPost("trips/{tripId:int}/expenses")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> Create(int tripId, ExpenseSaveDto dto)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var expense = new Expense { TripId = tripId };
        var error = await ApplyAsync(expense, dto);
        if (error is not null)
            return BadRequest(new { message = error });

        _db.Expenses.Add(expense);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, await LoadAsync(expense.Id));
    }

    /// <summary>Harcamayı ve paylarını günceller (ödeyen kişi / Kurucu)</summary>
    /// <remarks>PUT: api/expenses/7  (ödeyen kişi ya da Kurucu)</remarks>
    [HttpPut("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> Update(int id, ExpenseSaveDto dto)
    {
        var expense = await _db.Expenses.Include(e => e.Shares).FirstOrDefaultAsync(e => e.Id == id);
        var role = expense is null ? null : await _access.GetRoleAsync(expense.TripId, User);
        if (expense is null || role is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });
        if (!CanEdit(expense.PaidById, role.Value))
            return Forbid();

        var error = await ApplyAsync(expense, dto);
        if (error is not null)
            return BadRequest(new { message = error });

        await _db.SaveChangesAsync();
        return Ok(await LoadAsync(expense.Id));
    }

    /// <summary>Harcamayı siler (ödeyen kişi / Kurucu)</summary>
    /// <remarks>DELETE: api/expenses/7  (ödeyen kişi ya da Kurucu)</remarks>
    [HttpDelete("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var expense = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        var role = expense is null ? null : await _access.GetRoleAsync(expense.TripId, User);
        if (expense is null || role is null)
            return NotFound(new { message = $"{id} numaralı harcama bulunamadı." });
        if (!CanEdit(expense.PaidById, role.Value))
            return Forbid();

        _db.Expenses.Remove(expense); // paylar cascade ile silinir
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Borç özeti ve en az ödemeyle hesaplaşma listesi</summary>
    /// <remarks>GET: api/trips/5/expenses/summary  — kim ne ödedi, kime ne düştü, kim kime ne kadar ödemeli</remarks>
    [HttpGet("trips/{tripId:int}/expenses/summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseSummaryDto>> Summary(int tripId)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });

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

        // Üyeler + geziden ayrılmış ama harcaması/payı olan kişiler
        var userIds = paid.Keys.Union(owed.Keys)
            .Union(await _db.TripMembers.Where(m => m.TripId == tripId).Select(m => m.UserId).ToListAsync())
            .ToList();
        var names = await _db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        var members = userIds
            .Select(id => new MemberBalanceDto
            {
                UserId = id,
                FullName = names.GetValueOrDefault(id, "?"),
                Paid = paid.GetValueOrDefault(id),
                Owed = owed.GetValueOrDefault(id),
                Balance = paid.GetValueOrDefault(id) - owed.GetValueOrDefault(id)
            })
            .OrderByDescending(m => m.Balance)
            .ThenBy(m => m.FullName)
            .ToList();

        return Ok(new ExpenseSummaryDto
        {
            TripId = tripId,
            TotalAmount = paid.Values.Sum(),
            ExpenseCount = await _db.Expenses.CountAsync(e => e.TripId == tripId),
            Members = members,
            Settlements = ExpenseCalculator.Settle(members)
        });
    }

    /// Formdan gelen veriyi harcamaya uygular; hata varsa Türkçe mesajını döner.
    private async Task<string?> ApplyAsync(Expense expense, ExpenseSaveDto dto)
    {
        var memberIds = await _db.TripMembers
            .Where(m => m.TripId == expense.TripId)
            .Select(m => m.UserId)
            .ToListAsync();

        var paidById = string.IsNullOrWhiteSpace(dto.PaidById) ? User.GetUserId() : dto.PaidById;
        if (!memberIds.Contains(paidById))
            return "Ödeyen kişi gezinin üyesi olmalıdır.";

        Dictionary<string, decimal> shares;
        if (dto.Shares is { Count: > 0 })
        {
            // Kişi kişi tutar
            if (dto.Shares.Any(s => !memberIds.Contains(s.UserId)))
                return "Paylardaki herkes gezinin üyesi olmalıdır.";
            shares = dto.Shares.ToDictionary(s => s.UserId, s => s.Amount!.Value);
        }
        else
        {
            // Eşit bölüşüm: seçilen kişiler ya da gezinin tüm üyeleri
            var participants = dto.ParticipantIds is { Count: > 0 } ? dto.ParticipantIds.Distinct().ToList() : memberIds;
            if (participants.Any(id => !memberIds.Contains(id)))
                return "Harcamaya katılan herkes gezinin üyesi olmalıdır.";
            shares = ExpenseCalculator.SplitEqually(dto.Amount!.Value, participants);
        }

        expense.Description = dto.Description.Trim();
        expense.Amount = dto.Amount!.Value;
        expense.Date = dto.Date!.Value;
        expense.PaidById = paidById;

        // Paylar her kayıtta baştan yazılır
        expense.Shares.Clear();
        foreach (var (userId, amount) in shares.Where(s => s.Value > 0))
            expense.Shares.Add(new ExpenseShare { UserId = userId, ShareAmount = amount });

        return null;
    }

    // Düzenleyici en az olmalı; ayrıca harcamayı ödeyen kişi olmalı ya da Kurucu olmalı
    private bool CanEdit(string paidById, TripRole role) =>
        role >= TripRole.Editor && (role == TripRole.Owner || paidById == User.GetUserId());

    private async Task<ExpenseDto?> LoadAsync(int id)
    {
        var expense = await QueryExpenses().FirstOrDefaultAsync(e => e.Id == id);
        if (expense is null)
            return null;

        var role = await _access.GetRoleAsync(expense.TripId, User);
        if (role is null)
            return null;

        expense.CanEdit = CanEdit(expense.PaidById, role.Value);
        return expense;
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
