using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Data;
using OrtakRota.Api.Dtos;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Controllers;

// Kullanıcı yönetimi — yalnızca Admin rolüne açık
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class UsersController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _db;

    public UsersController(UserManager<AppUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    /// <summary>Tüm kullanıcılar, isteğe bağlı aramayla (yalnızca Admin)</summary>
    /// <remarks>GET: api/users?search=ayse  — ad veya e-postada arar</remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<AdminUserDto>>> GetAll(string? search)
    {
        var query = _db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(term)
                                     || (u.Email != null && u.Email.ToLower().Contains(term)));
        }

        var users = await query
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.LockoutEnd,
                u.CreatedAt,
                TripCount = _db.TripMembers.Count(m => m.UserId == u.Id)
            })
            .ToListAsync();

        var roles = await UserRolesAsync(users.Select(u => u.Id).ToList());
        var now = DateTimeOffset.UtcNow;

        return Ok(users.Select(u => new AdminUserDto
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email ?? string.Empty,
            Roles = roles.GetValueOrDefault(u.Id) ?? new List<string>(),
            IsLocked = u.LockoutEnd != null && u.LockoutEnd > now,
            TripCount = u.TripCount,
            CreatedAt = u.CreatedAt
        }).ToList());
    }

    /// <summary>Kullanıcı detayı ve üyesi olduğu geziler (yalnızca Admin)</summary>
    /// <remarks>GET: api/users/{id}  — kullanıcı ve üyesi olduğu geziler</remarks>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDetailDto>> GetById(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound(new { message = "Kullanıcı bulunamadı." });

        var trips = await _db.TripMembers
            .AsNoTracking()
            .Where(m => m.UserId == id)
            .OrderByDescending(m => m.Trip.StartDate)
            .Select(m => new AdminUserTripDto
            {
                TripId = m.TripId,
                Name = m.Trip.Name,
                Role = m.Role.ToString(),
                StartDate = m.Trip.StartDate,
                EndDate = m.Trip.EndDate
            })
            .ToListAsync();

        return Ok(new AdminUserDetailDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Roles = (await _userManager.GetRolesAsync(user)).ToList(),
            IsLocked = await _userManager.IsLockedOutAsync(user),
            TripCount = trips.Count,
            CreatedAt = user.CreatedAt,
            Trips = trips
        });
    }

    /// <summary>Kullanıcının site rolünü değiştirir (yalnızca Admin)</summary>
    /// <remarks>PUT: api/users/{id}/role  { "role": "Admin" }  — kullanıcının tek site rolü olur</remarks>
    [HttpPut("{id}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRole(string id, UpdateUserRoleDto dto)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound(new { message = "Kullanıcı bulunamadı." });

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Count == 1 && currentRoles[0] == dto.Role)
            return NoContent();

        if (dto.Role != DbSeeder.AdminRole && currentRoles.Contains(DbSeeder.AdminRole))
        {
            if (id == User.GetUserId())
                return BadRequest(new { message = "Kendi yönetici rolünü kaldıramazsın." });
            if ((await _userManager.GetUsersInRoleAsync(DbSeeder.AdminRole)).Count <= 1)
                return BadRequest(new { message = "Sistemde en az bir yönetici kalmalıdır." });
        }

        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, dto.Role);
        return NoContent();
    }

    /// <summary>Hesabı askıya alır ya da açar (yalnızca Admin)</summary>
    /// <remarks>PUT: api/users/{id}/lock  { "isLocked": true }  — askıya alınan kullanıcı giriş yapamaz</remarks>
    [HttpPut("{id}/lock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetLock(string id, LockUserDto dto)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound(new { message = "Kullanıcı bulunamadı." });
        if (id == User.GetUserId())
            return BadRequest(new { message = "Kendi hesabını askıya alamazsın." });

        if (dto.IsLocked!.Value)
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            // Süresiz askı: çok ileri bir tarih verilir
            await _userManager.SetLockoutEndDateAsync(user, new DateTimeOffset(2999, 12, 31, 0, 0, 0, TimeSpan.Zero));
        }
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
        }
        return NoContent();
    }

    // Kullanıcı kimliği -> rol adları (tek sorguda)
    private async Task<Dictionary<string, List<string>>> UserRolesAsync(List<string> userIds)
    {
        var pairs = await (from ur in _db.UserRoles
                           join r in _db.Roles on ur.RoleId equals r.Id
                           where userIds.Contains(ur.UserId)
                           select new { ur.UserId, r.Name })
                          .ToListAsync();
        return pairs
            .GroupBy(p => p.UserId)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Name!).OrderBy(n => n).ToList());
    }
}
