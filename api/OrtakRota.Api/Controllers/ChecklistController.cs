using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Dtos;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Controllers;

// Ortak "Yanımıza Alınacaklar" listesi
// Tüm üyeler listeyi görür; madde ekleme, işaretleme, düzenleme ve silme Kurucu ve Düzenleyiciye açıktır.
[ApiController]
[Route("api")]
[Produces("application/json")]
[Authorize]
public class ChecklistController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;

    public ChecklistController(AppDbContext db, TripAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Gezinin "Yanımıza Alınacaklar" listesi</summary>
    /// <remarks>GET: api/trips/5/checklist</remarks>
    [HttpGet("trips/{tripId:int}/checklist")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistDto>> GetAll(int tripId)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });

        var items = await _db.ChecklistItems
            .AsNoTracking()
            .Where(c => c.TripId == tripId)
            .OrderBy(c => c.IsDone)
            .ThenBy(c => c.CreatedAt)
            .Select(c => new ChecklistItemDto
            {
                Id = c.Id,
                TripId = c.TripId,
                Text = c.Text,
                IsDone = c.IsDone,
                CheckedById = c.CheckedById,
                CheckedByName = c.CheckedBy != null ? c.CheckedBy.FullName : null,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return Ok(new ChecklistDto
        {
            TripId = tripId,
            TotalCount = items.Count,
            DoneCount = items.Count(i => i.IsDone),
            CanEdit = role >= TripRole.Editor,
            Items = items
        });
    }

    /// <summary>Listeye madde ekler (Kurucu / Düzenleyici)</summary>
    /// <remarks>POST: api/trips/5/checklist  { "text": "Pasaport" }</remarks>
    [HttpPost("trips/{tripId:int}/checklist")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> Create(int tripId, ChecklistItemSaveDto dto)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var text = dto.Text.Trim();
        if (await IsDuplicateAsync(tripId, text, exceptId: null))
        {
            ModelState.AddModelError(nameof(dto.Text), "Bu madde listede zaten var.");
            return ValidationProblem(ModelState);
        }

        var item = new ChecklistItem { TripId = tripId, Text = text };
        _db.ChecklistItems.Add(item);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, await LoadAsync(item.Id));
    }

    /// <summary>Tek bir liste maddesi</summary>
    /// <remarks>GET: api/checklist/7</remarks>
    [HttpGet("checklist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> GetById(int id)
    {
        var tripId = await _db.ChecklistItems.Where(c => c.Id == id).Select(c => (int?)c.TripId).FirstOrDefaultAsync();
        if (tripId is null || await _access.GetRoleAsync(tripId.Value, User) is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });

        return Ok(await LoadAsync(id));
    }

    /// <summary>Madde metnini günceller (Kurucu / Düzenleyici)</summary>
    /// <remarks>PUT: api/checklist/7  { "text": "Pasaport ve kimlik" }</remarks>
    [HttpPut("checklist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> Update(int id, ChecklistItemSaveDto dto)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        var role = item is null ? null : await _access.GetRoleAsync(item.TripId, User);
        if (item is null || role is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var text = dto.Text.Trim();
        if (await IsDuplicateAsync(item.TripId, text, exceptId: id))
        {
            ModelState.AddModelError(nameof(dto.Text), "Bu madde listede zaten var.");
            return ValidationProblem(ModelState);
        }

        item.Text = text;
        await _db.SaveChangesAsync();
        return Ok(await LoadAsync(id));
    }

    /// <summary>Maddeyi işaretler ya da işareti kaldırır (Kurucu / Düzenleyici)</summary>
    /// <remarks>PUT: api/checklist/7/done  { "isDone": true }  — işaretleyen kişi kaydedilir</remarks>
    [HttpPut("checklist/{id:int}/done")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> SetDone(int id, ChecklistToggleDto dto)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        var role = item is null ? null : await _access.GetRoleAsync(item.TripId, User);
        if (item is null || role is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        item.IsDone = dto.IsDone!.Value;
        item.CheckedById = item.IsDone ? User.GetUserId() : null;
        await _db.SaveChangesAsync();
        return Ok(await LoadAsync(id));
    }

    /// <summary>Liste maddesini siler (Kurucu / Düzenleyici)</summary>
    /// <remarks>DELETE: api/checklist/7</remarks>
    [HttpDelete("checklist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        var role = item is null ? null : await _access.GetRoleAsync(item.TripId, User);
        if (item is null || role is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        _db.ChecklistItems.Remove(item);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Tamamlanan maddeleri topluca siler (Kurucu / Düzenleyici)</summary>
    /// <remarks>DELETE: api/trips/5/checklist/done  — tamamlanan maddeleri topluca temizler</remarks>
    [HttpDelete("trips/{tripId:int}/checklist/done")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ClearDone(int tripId)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var deleted = await _db.ChecklistItems
            .Where(c => c.TripId == tripId && c.IsDone)
            .ExecuteDeleteAsync();
        return Ok(new { deleted });
    }

    // Aynı gezide aynı metinli (büyük/küçük harf farkı gözetmeden) ikinci madde eklenmez
    private Task<bool> IsDuplicateAsync(int tripId, string text, int? exceptId)
    {
        var lower = text.ToLower();
        return _db.ChecklistItems.AnyAsync(c =>
            c.TripId == tripId && c.Id != exceptId && c.Text.ToLower() == lower);
    }

    private Task<ChecklistItemDto> LoadAsync(int id) =>
        _db.ChecklistItems
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ChecklistItemDto
            {
                Id = c.Id,
                TripId = c.TripId,
                Text = c.Text,
                IsDone = c.IsDone,
                CheckedById = c.CheckedById,
                CheckedByName = c.CheckedBy != null ? c.CheckedBy.FullName : null,
                CreatedAt = c.CreatedAt
            })
            .FirstAsync();
}
