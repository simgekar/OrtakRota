using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Dtos;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Controllers;

/// <summary>Giriş yapan kullanıcının profili</summary>
[ApiController]
[Route("api/profile")]
[Produces("application/json")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _db;

    public ProfileController(UserManager<AppUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    /// <summary>Profil bilgileri ve uygulamadaki özet sayılar</summary>
    /// <remarks>GET: api/profile</remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ProfileDto>> Get()
    {
        var user = await _userManager.FindByIdAsync(User.GetUserId());
        if (user is null)
            return Unauthorized();

        return Ok(await BuildAsync(user));
    }

    /// <summary>Ad soyadı günceller</summary>
    /// <remarks>PUT: api/profile  { "fullName": "Demo Kullanıcı" }  — yeni ad bir sonraki girişte token'a da yansır</remarks>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ProfileDto>> Update(UpdateProfileDto dto)
    {
        var user = await _userManager.FindByIdAsync(User.GetUserId());
        if (user is null)
            return Unauthorized();

        user.FullName = dto.FullName.Trim();
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(nameof(dto.FullName), error.Description);
            return ValidationProblem(ModelState);
        }

        return Ok(await BuildAsync(user));
    }

    /// <summary>Şifreyi değiştirir</summary>
    /// <remarks>PUT: api/profile/password  — mevcut şifre doğru olmalı, yeni şifre en az 6 karakter</remarks>
    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var user = await _userManager.FindByIdAsync(User.GetUserId());
        if (user is null)
            return Unauthorized();

        if (!await _userManager.CheckPasswordAsync(user, dto.CurrentPassword))
        {
            ModelState.AddModelError(nameof(dto.CurrentPassword), "Mevcut şifre hatalı.");
            return ValidationProblem(ModelState);
        }
        if (dto.CurrentPassword == dto.NewPassword)
        {
            ModelState.AddModelError(nameof(dto.NewPassword), "Yeni şifre mevcut şifreden farklı olmalıdır.");
            return ValidationProblem(ModelState);
        }

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(nameof(dto.NewPassword), PasswordError(error));
            return ValidationProblem(ModelState);
        }
        return NoContent();
    }

    private async Task<ProfileDto> BuildAsync(AppUser user)
    {
        var paid = _db.Expenses.Where(e => e.PaidById == user.Id);

        return new ProfileDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Roles = (await _userManager.GetRolesAsync(user)).ToList(),
            CreatedAt = user.CreatedAt,
            TripCount = await _db.TripMembers.CountAsync(m => m.UserId == user.Id),
            OwnedTripCount = await _db.TripMembers.CountAsync(m => m.UserId == user.Id && m.Role == TripRole.Owner),
            PlaceCount = await _db.Places.CountAsync(p => p.AddedById == user.Id),
            PaidExpenseCount = await paid.CountAsync(),
            TotalPaid = await paid.SumAsync(e => (decimal?)e.Amount) ?? 0
        };
    }

    // Identity'nin İngilizce şifre hatalarını Türkçeye çevirir
    private static string PasswordError(IdentityError error) => error.Code switch
    {
        "PasswordTooShort" => "Yeni şifre en az 6 karakter olmalıdır.",
        "PasswordRequiresDigit" => "Yeni şifre en az bir rakam içermelidir.",
        "PasswordRequiresLower" => "Yeni şifre en az bir küçük harf içermelidir.",
        "PasswordRequiresUpper" => "Yeni şifre en az bir büyük harf içermelidir.",
        _ => error.Description
    };
}
