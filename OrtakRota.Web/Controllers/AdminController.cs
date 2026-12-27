using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;
using OrtakRota.Web.Services;
using OrtakRota.Web.ViewModels;

namespace OrtakRota.Web.Controllers;

// Yönetici paneli: yalnızca Admin rolündeki kullanıcılar erişebilir
[Authorize(Roles = DbSeeder.AdminRole)]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly TripNotifier _notifier;

    public AdminController(AppDbContext db, UserManager<AppUser> userManager, TripNotifier notifier)
    {
        _db = db;
        _userManager = userManager;
        _notifier = notifier;
    }

    // GET: /Admin — özet istatistikler, son 14 günün etkinliği, en hareketli geziler, incelenmesi gereken içerik
    public async Task<IActionResult> Index()
    {
        var adminIds = await GetAdminIdsAsync();
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(DateTime.Today);

        var model = new AdminDashboardViewModel
        {
            UserCount = await _db.Users.CountAsync(),
            AdminCount = adminIds.Count,
            LockedCount = await _db.Users.CountAsync(u => u.LockoutEnd != null && u.LockoutEnd > now),
            TripCount = await _db.Trips.CountAsync(),
            ActiveTripCount = await _db.Trips.CountAsync(t => t.StartDate <= today && t.EndDate >= today),
            UpcomingTripCount = await _db.Trips.CountAsync(t => t.StartDate > today),
            PlaceCount = await _db.Places.CountAsync(),
            VoteCount = await _db.Votes.CountAsync(),
            ItineraryItemCount = await _db.ItineraryItems.CountAsync(),
            ExpenseCount = await _db.Expenses.CountAsync(),
            ExpenseTotal = await _db.Expenses.SumAsync(e => (decimal?)e.Amount) ?? 0,
            ChecklistCount = await _db.ChecklistItems.CountAsync(),
            ChecklistDoneCount = await _db.ChecklistItems.CountAsync(c => c.IsDone),
            RecentUsers = await QueryUsers(now).OrderByDescending(u => u.CreatedAt).Take(5).ToListAsync(),
            RecentTrips = await QueryTrips().OrderByDescending(t => t.CreatedAt).Take(5).ToListAsync(),
            BusiestTrips = await _db.Trips
                .AsNoTracking()
                .Select(t => new AdminBusyTripRow
                {
                    Id = t.Id,
                    Name = t.Name,
                    OwnerName = t.Owner.FullName,
                    MemberCount = t.Members.Count,
                    PlaceCount = t.Places.Count,
                    ExpenseCount = t.Expenses.Count,
                    ItineraryCount = t.ItineraryItems.Count,
                    ChecklistCount = t.ChecklistItems.Count
                })
                .OrderByDescending(t => t.PlaceCount + t.ExpenseCount + t.ItineraryCount + t.ChecklistCount)
                .ThenBy(t => t.Name)
                .Take(5)
                .ToListAsync(),
            Activity = await BuildActivityAsync(14),
            FlaggedCount = (await LoadContentAsync()).Count(c => c.Reasons.Count > 0)
        };

        foreach (var user in model.RecentUsers)
            user.IsAdmin = adminIds.Contains(user.Id);

        return View(model);
    }

    // GET: /Admin/Users?q=ali
    public async Task<IActionResult> Users(string? q)
    {
        var adminIds = await GetAdminIdsAsync();
        var query = QueryUsers(DateTimeOffset.UtcNow);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }

        var users = await query.OrderBy(u => u.FullName).ToListAsync();
        foreach (var user in users)
            user.IsAdmin = adminIds.Contains(user.Id);

        ViewData["Query"] = q;
        return View(users);
    }

    // POST: /Admin/ToggleAdmin — Admin rolünü verir ya da geri alır
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAdmin(string id)
    {
        if (id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "Kendi yönetici yetkini kaldıramazsın.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        if (await _userManager.IsInRoleAsync(user, DbSeeder.AdminRole))
        {
            await _userManager.RemoveFromRoleAsync(user, DbSeeder.AdminRole);
            TempData["Message"] = $"{user.FullName} artık yönetici değil.";
        }
        else
        {
            await _userManager.AddToRoleAsync(user, DbSeeder.AdminRole);
            TempData["Message"] = $"{user.FullName} yönetici yapıldı.";
        }

        // Rol değişikliğinin kullanıcının açık oturumuna da yansıması için
        await _userManager.UpdateSecurityStampAsync(user);
        return RedirectToAction(nameof(Users));
    }

    // POST: /Admin/ToggleLock — hesabı kilitler ya da kilidini açar
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(string id)
    {
        if (id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "Kendi hesabını kilitleyemezsin.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        if (await _userManager.IsLockedOutAsync(user))
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            TempData["Message"] = $"{user.FullName} hesabının kilidi açıldı.";
        }
        else
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            // Kilitlenen kullanıcının açık oturumu da geçersiz olsun
            await _userManager.UpdateSecurityStampAsync(user);
            TempData["Message"] = $"{user.FullName} hesabı kilitlendi; artık giriş yapamaz.";
        }

        return RedirectToAction(nameof(Users));
    }

    // GET: /Admin/Trips?q=istanbul
    public async Task<IActionResult> Trips(string? q)
    {
        var query = QueryTrips();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(t => t.Name.ToLower().Contains(term) || t.OwnerName.ToLower().Contains(term));
        }

        ViewData["Query"] = q;
        return View(await query.OrderByDescending(t => t.CreatedAt).ToListAsync());
    }

    // GET: /Admin/Places?tripId=3&q=müze
    public async Task<IActionResult> Places(int? tripId, string? q)
    {
        var query = _db.Places.AsNoTracking();
        if (tripId.HasValue)
            query = query.Where(p => p.TripId == tripId.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        var model = new AdminPlacesViewModel
        {
            TripId = tripId,
            Query = q,
            Places = await query
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new AdminPlaceRow
                {
                    Id = p.Id,
                    TripId = p.TripId,
                    TripName = p.Trip.Name,
                    Name = p.Name,
                    Category = p.Category,
                    AddedByName = p.AddedBy.FullName,
                    Score = p.Votes.Sum(v => v.Value),
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync(),
            Trips = await _db.Trips
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new AdminTripOption { Id = t.Id, Name = t.Name })
                .ToListAsync()
        };

        return View(model);
    }

    // POST: /Admin/DeletePlace — uygunsuz ya da hatalı mekanı kaldırır
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePlace(int id, int? tripId)
    {
        var place = await _db.Places.FirstOrDefaultAsync(p => p.Id == id);
        if (place is null)
            return NotFound();

        _db.Places.Remove(place);
        await _db.SaveChangesAsync();

        TempData["Message"] = $"\"{place.Name}\" mekanı silindi.";
        return RedirectToAction(nameof(Places), new { tripId });
    }

    // GET: /Admin/Moderation?type=place&flagged=true&q=bilet — içerik denetimi:
    // mekan adları ve notları, harcama açıklamaları ve liste maddeleri tek listede, şüpheliler işaretli
    public async Task<IActionResult> Moderation(string? type, bool flagged = false, string? q = null)
    {
        var rows = await LoadContentAsync();
        var model = new AdminContentViewModel
        {
            Type = type,
            OnlyFlagged = flagged,
            Query = q,
            TotalCount = rows.Count,
            FlaggedCount = rows.Count(r => r.Reasons.Count > 0)
        };

        if (!string.IsNullOrEmpty(type))
            rows = rows.Where(r => r.Type == type).ToList();
        if (flagged)
            rows = rows.Where(r => r.Reasons.Count > 0).ToList();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            rows = rows.Where(r =>
                    r.Text.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                    || r.TripName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                    || r.AuthorName.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .ToList();
        }

        // Şüpheliler en üstte, sonra en yeniler
        model.Rows = rows
            .OrderByDescending(r => r.Reasons.Count > 0)
            .ThenByDescending(r => r.CreatedAt)
            .Take(200)
            .ToList();
        return View(model);
    }

    // POST: /Admin/DeleteContent — denetimde uygunsuz bulunan içeriği kaldırır ve gezideki üyelere anında bildirir
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteContent(string type, int id, string? returnType, bool returnFlagged = false, string? returnQ = null)
    {
        string? removed = null;
        switch (type)
        {
            case AdminContentRow.PlaceType:
                var place = await _db.Places.FirstOrDefaultAsync(p => p.Id == id);
                if (place is null)
                    break;
                _db.Places.Remove(place);
                await _db.SaveChangesAsync();
                await _notifier.PlaceChangedAsync(place.TripId, "deleted", place.Id, place.Name, User);
                removed = $"\"{place.Name}\" mekanı";
                break;

            case AdminContentRow.ExpenseType:
                var expense = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == id);
                if (expense is null)
                    break;
                _db.Expenses.Remove(expense);
                await _db.SaveChangesAsync();
                await _notifier.ExpenseChangedAsync(expense.TripId, $"\"{expense.Description}\" harcamasını yönetici olarak kaldırdı", User);
                removed = $"\"{expense.Description}\" harcaması";
                break;

            case AdminContentRow.ChecklistType:
                var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
                if (item is null)
                    break;
                _db.ChecklistItems.Remove(item);
                await _db.SaveChangesAsync();
                await _notifier.ChecklistChangedAsync(item.TripId, $"\"{item.Text}\" maddesini yönetici olarak kaldırdı", User);
                removed = $"\"{item.Text}\" maddesi";
                break;

            default:
                return BadRequest();
        }

        if (removed is null)
            TempData["Error"] = "İçerik bulunamadı; başka bir yönetici silmiş olabilir.";
        else
            TempData["Message"] = $"{removed} kaldırıldı.";

        return RedirectToAction(nameof(Moderation), new { type = returnType, flagged = returnFlagged, q = returnQ });
    }

    // Son 'days' günde her gün kaç kullanıcı, gezi, mekan ve harcama eklendiğini sayar.
    // Veri küçük olduğu için tarihler belleğe alınıp gruplanır (sunucu saat dilimine göre gün).
    private async Task<List<AdminActivityDay>> BuildActivityAsync(int days)
    {
        var firstDay = DateTime.Today.AddDays(-(days - 1));
        var since = firstDay.ToUniversalTime();

        var users = await _db.Users.Where(u => u.CreatedAt >= since).Select(u => u.CreatedAt).ToListAsync();
        var trips = await _db.Trips.Where(t => t.CreatedAt >= since).Select(t => t.CreatedAt).ToListAsync();
        var places = await _db.Places.Where(p => p.CreatedAt >= since).Select(p => p.CreatedAt).ToListAsync();
        var expenses = await _db.Expenses.Where(e => e.CreatedAt >= since).Select(e => e.CreatedAt).ToListAsync();

        static int CountOn(List<DateTime> dates, DateTime day) =>
            dates.Count(d => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().Date == day);

        return Enumerable.Range(0, days)
            .Select(i => firstDay.AddDays(i))
            .Select(day => new AdminActivityDay
            {
                Date = DateOnly.FromDateTime(day),
                Users = CountOn(users, day),
                Trips = CountOn(trips, day),
                Places = CountOn(places, day),
                Expenses = CountOn(expenses, day)
            })
            .ToList();
    }

    // Denetlenecek tüm metinleri tek tip satırlara çevirir ve her birini ContentModeration'dan geçirir
    private async Task<List<AdminContentRow>> LoadContentAsync()
    {
        var places = await _db.Places
            .AsNoTracking()
            .Select(p => new AdminContentRow
            {
                Type = AdminContentRow.PlaceType,
                Id = p.Id,
                TripId = p.TripId,
                TripName = p.Trip.Name,
                Text = p.Note == null || p.Note == "" ? p.Name : p.Name + " — " + p.Note,
                AuthorName = p.AddedBy.FullName,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();

        var expenses = await _db.Expenses
            .AsNoTracking()
            .Select(e => new AdminContentRow
            {
                Type = AdminContentRow.ExpenseType,
                Id = e.Id,
                TripId = e.TripId,
                TripName = e.Trip.Name,
                Text = e.Description,
                AuthorName = e.PaidBy.FullName,
                CreatedAt = e.CreatedAt
            })
            .ToListAsync();

        var checklist = await _db.ChecklistItems
            .AsNoTracking()
            .Select(c => new AdminContentRow
            {
                Type = AdminContentRow.ChecklistType,
                Id = c.Id,
                TripId = c.TripId,
                TripName = c.Trip.Name,
                Text = c.Text,
                AuthorName = "",
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        var rows = places.Concat(expenses).Concat(checklist).ToList();
        foreach (var row in rows)
            row.Reasons = ContentModeration.Check(row.Text).ToList();
        return rows;
    }

    private async Task<HashSet<string>> GetAdminIdsAsync() =>
        (await _userManager.GetUsersInRoleAsync(DbSeeder.AdminRole)).Select(u => u.Id).ToHashSet();

    private IQueryable<AdminUserRow> QueryUsers(DateTimeOffset now) =>
        _db.Users
            .AsNoTracking()
            .Select(u => new AdminUserRow
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                IsLocked = u.LockoutEnd != null && u.LockoutEnd > now,
                TripCount = u.TripMemberships.Count,
                CreatedAt = u.CreatedAt
            });

    private IQueryable<AdminTripRow> QueryTrips() =>
        _db.Trips
            .AsNoTracking()
            .Select(t => new AdminTripRow
            {
                Id = t.Id,
                Name = t.Name,
                OwnerName = t.Owner.FullName,
                StartDate = t.StartDate,
                EndDate = t.EndDate,
                MemberCount = t.Members.Count,
                PlaceCount = t.Places.Count,
                CreatedAt = t.CreatedAt
            });
}
