using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Data;
using OrtakRota.Api.Dtos;
using OrtakRota.Web.Data;

namespace OrtakRota.Api.Controllers;

// Yönetim paneli: özet sayılar, roller ve tüm geziler — yalnızca Admin rolüne açık
[ApiController]
[Route("api/admin")]
[Produces("application/json")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Sistem geneli özet sayılar (yalnızca Admin)</summary>
    /// <remarks>GET: api/admin/stats</remarks>
    [HttpGet("stats")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminStatsDto>> Stats()
    {
        var now = DateTimeOffset.UtcNow;
        var adminRoleId = await _db.Roles
            .Where(r => r.Name == DbSeeder.AdminRole)
            .Select(r => r.Id)
            .FirstOrDefaultAsync();

        return Ok(new AdminStatsDto
        {
            UserCount = await _db.Users.CountAsync(),
            AdminCount = await _db.UserRoles.CountAsync(ur => ur.RoleId == adminRoleId),
            LockedUserCount = await _db.Users.CountAsync(u => u.LockoutEnd != null && u.LockoutEnd > now),
            TripCount = await _db.Trips.CountAsync(),
            PlaceCount = await _db.Places.CountAsync(),
            ExpenseCount = await _db.Expenses.CountAsync(),
            TotalExpenseAmount = await _db.Expenses.SumAsync(e => (decimal?)e.Amount) ?? 0,
            ChecklistItemCount = await _db.ChecklistItems.CountAsync()
        });
    }

    /// <summary>Site rolleri ve her roldeki kullanıcı sayısı (yalnızca Admin)</summary>
    /// <remarks>GET: api/admin/roles  — site rolleri ve her roldeki kullanıcı sayısı</remarks>
    [HttpGet("roles")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<RoleDto>>> Roles()
    {
        var roles = await _db.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto
            {
                Name = r.Name ?? string.Empty,
                UserCount = _db.UserRoles.Count(ur => ur.RoleId == r.Id)
            })
            .ToListAsync();
        return Ok(roles);
    }

    /// <summary>Sistemdeki tüm geziler, isteğe bağlı aramayla (yalnızca Admin)</summary>
    /// <remarks>GET: api/admin/trips?search=kapadokya  — sistemdeki tüm geziler (en yeni en üstte)</remarks>
    [HttpGet("trips")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AdminTripDto>>> Trips(string? search)
    {
        var query = _db.Trips.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t => t.Name.ToLower().Contains(term)
                                     || t.Owner.FullName.ToLower().Contains(term));
        }

        var trips = await query
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new AdminTripDto
            {
                Id = t.Id,
                Name = t.Name,
                OwnerName = t.Owner.FullName,
                OwnerEmail = t.Owner.Email ?? string.Empty,
                StartDate = t.StartDate,
                EndDate = t.EndDate,
                MemberCount = t.Members.Count,
                PlaceCount = t.Places.Count,
                ExpenseCount = t.Expenses.Count,
                TotalExpenseAmount = t.Expenses.Sum(e => (decimal?)e.Amount) ?? 0,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();
        return Ok(trips);
    }

    /// <summary>Bir geziyi içindeki her şeyle birlikte siler (yalnızca Admin)</summary>
    /// <remarks>DELETE: api/admin/trips/5  — uygunsuz ya da terk edilmiş geziyi siler (içindeki her şeyle birlikte)</remarks>
    [HttpDelete("trips/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTrip(int id)
    {
        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.Id == id);
        if (trip is null)
            return NotFound(new { message = $"{id} numaralı gezi bulunamadı." });

        _db.Trips.Remove(trip);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
