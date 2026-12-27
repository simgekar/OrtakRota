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

// Ortak "Yanımıza Alınacaklar" listesi.
// Gezinin tüm üyeleri listeyi görür; ekleme, işaretleme, düzenleme ve silme Kurucu ve Düzenleyiciye açıktır.
[ApiController]
[Route("api")]
[Authorize]
[Produces("application/json")]
[Tags("Yanımıza Alınacaklar")]
public class ChecklistApiController : ControllerBase
{
    private static readonly CultureInfo TurkishCulture = new("tr-TR");

    private readonly AppDbContext _db;
    private readonly TripAccessService _access;
    private readonly TripNotifier _notifier;

    public ChecklistApiController(AppDbContext db, TripAccessService access, TripNotifier notifier)
    {
        _db = db;
        _access = access;
        _notifier = notifier;
    }

    // GET: api/trips/5/checklist — önce yapılmamış maddeler, sonra tamamlananlar
    [HttpGet("trips/{tripId:int}/checklist")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistDto>> GetAll(int tripId)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanViewAsync(tripId, User))
            return Forbid();

        var items = await QueryItems()
            .Where(c => c.TripId == tripId)
            .OrderBy(c => c.IsDone)
            .ThenBy(c => c.CreatedAt)
            .ToListAsync();

        return Ok(new ChecklistDto
        {
            TripId = tripId,
            TotalCount = items.Count,
            DoneCount = items.Count(i => i.IsDone),
            CanEdit = await _access.CanEditAsync(tripId, User),
            Items = items
        });
    }

    // POST: api/trips/5/checklist  { "text": "Pasaport" }
    [HttpPost("trips/{tripId:int}/checklist")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> Create(int tripId, ChecklistItemSaveDto dto)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanEditAsync(tripId, User))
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
        await _notifier.ChecklistChangedAsync(tripId, $"listeye \"{text}\" ekledi", User);

        var created = await QueryItems().FirstAsync(c => c.Id == item.Id);
        return CreatedAtAction(nameof(GetAll), new { tripId }, created);
    }

    // PUT: api/checklist/7  { "text": "Pasaport ve kimlik" }
    [HttpPut("checklist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> Update(int id, ChecklistItemSaveDto dto)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        if (item is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (!await _access.CanEditAsync(item.TripId, User))
            return Forbid();

        var text = dto.Text.Trim();
        if (await IsDuplicateAsync(item.TripId, text, exceptId: id))
        {
            ModelState.AddModelError(nameof(dto.Text), "Bu madde listede zaten var.");
            return ValidationProblem(ModelState);
        }

        var oldText = item.Text;
        item.Text = text;
        await _db.SaveChangesAsync();
        await _notifier.ChecklistChangedAsync(item.TripId, $"\"{oldText}\" maddesini \"{text}\" olarak değiştirdi", User);

        return Ok(await QueryItems().FirstAsync(c => c.Id == id));
    }

    // PUT: api/checklist/7/done  { "isDone": true } — işaretleyen kişi kaydedilir
    [HttpPut("checklist/{id:int}/done")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChecklistItemDto>> SetDone(int id, ChecklistToggleDto dto)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        if (item is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (!await _access.CanEditAsync(item.TripId, User))
            return Forbid();

        item.IsDone = dto.IsDone!.Value;
        item.CheckedById = item.IsDone ? TripAccessService.GetUserId(User) : null;
        await _db.SaveChangesAsync();
        await _notifier.ChecklistChangedAsync(item.TripId,
            item.IsDone ? $"\"{item.Text}\" maddesini işaretledi" : $"\"{item.Text}\" maddesinin işaretini kaldırdı", User);

        return Ok(await QueryItems().FirstAsync(c => c.Id == id));
    }

    // DELETE: api/checklist/7
    [HttpDelete("checklist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.ChecklistItems.FirstOrDefaultAsync(c => c.Id == id);
        if (item is null)
            return NotFound(new { message = $"{id} numaralı madde bulunamadı." });
        if (!await _access.CanEditAsync(item.TripId, User))
            return Forbid();

        _db.ChecklistItems.Remove(item);
        await _db.SaveChangesAsync();
        await _notifier.ChecklistChangedAsync(item.TripId, $"\"{item.Text}\" maddesini sildi", User);

        return NoContent();
    }

    // DELETE: api/trips/5/checklist/done — tamamlanan maddeleri topluca temizler
    [HttpDelete("trips/{tripId:int}/checklist/done")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ClearDone(int tripId)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanEditAsync(tripId, User))
            return Forbid();

        var deleted = await _db.ChecklistItems
            .Where(c => c.TripId == tripId && c.IsDone)
            .ExecuteDeleteAsync();
        if (deleted > 0)
            await _notifier.ChecklistChangedAsync(tripId, $"tamamlanan {deleted} maddeyi temizledi", User);

        return Ok(new { deleted });
    }

    // Aynı gezide aynı metinli (büyük/küçük harf farkı gözetmeden) ikinci madde eklenmez.
    // Karşılaştırma C# tarafında Türkçe kurallarla yapılır: veritabanının LOWER() fonksiyonu
    // "C" yerel ayarıyla kurulmuş PostgreSQL'de "Ş", "İ", "Ç" gibi harfleri küçültmez
    // ve "Şarj aleti" ile "şarj aleti" farklı sanılırdı.
    private async Task<bool> IsDuplicateAsync(int tripId, string text, int? exceptId)
    {
        var lower = text.ToLower(TurkishCulture);
        var existing = await _db.ChecklistItems
            .Where(c => c.TripId == tripId && c.Id != exceptId)
            .Select(c => c.Text)
            .ToListAsync();
        return existing.Any(t => t.ToLower(TurkishCulture) == lower);
    }

    private IQueryable<ChecklistItemDto> QueryItems() =>
        _db.ChecklistItems
            .AsNoTracking()
            .Select(c => new ChecklistItemDto
            {
                Id = c.Id,
                TripId = c.TripId,
                Text = c.Text,
                IsDone = c.IsDone,
                CheckedById = c.CheckedById,
                CheckedByName = c.CheckedBy != null ? c.CheckedBy.FullName : null,
                CreatedAt = c.CreatedAt
            });
}
