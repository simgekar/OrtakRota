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

[ApiController]
[Route("api")]
[Authorize]
[Produces("application/json")]
[Tags("Günlük Plan")]
public class ItineraryApiController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;
    private readonly TripNotifier _notifier;

    public ItineraryApiController(AppDbContext db, TripAccessService access, TripNotifier notifier)
    {
        _db = db;
        _access = access;
        _notifier = notifier;
    }

    // GET: api/trips/5/itinerary — gezinin günlük planı (gün ve sıraya göre)
    [HttpGet("trips/{tripId:int}/itinerary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ItineraryItemDto>>> GetByTrip(int tripId)
    {
        if (!await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanViewAsync(tripId, User))
            return Forbid();

        var items = await QueryItems()
            .Where(i => i.TripId == tripId)
            .OrderBy(i => i.DayNumber)
            .ThenBy(i => i.OrderIndex)
            .ToListAsync();

        return Ok(Finish(items));
    }

    // POST: api/trips/5/itinerary — fikir havuzundaki bir mekanı bir günün sonuna ekler
    [HttpPost("trips/{tripId:int}/itinerary")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryItemDto>> Create(int tripId, ItineraryCreateDto dto)
    {
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId);
        if (trip is null)
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanEditAsync(tripId, User))
            return Forbid();

        var place = await _db.Places.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dto.PlaceId && p.TripId == tripId);
        if (place is null)
            ModelState.AddModelError(nameof(dto.PlaceId), "Bu mekan bu geziye ait değil.");
        if (dto.DayNumber > DayCount(trip))
            ModelState.AddModelError(nameof(dto.DayNumber), $"Bu gezi {DayCount(trip)} gün sürüyor.");
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var nextOrder = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && i.DayNumber == dto.DayNumber)
            .Select(i => (int?)i.OrderIndex)
            .MaxAsync() ?? -1;

        var item = new ItineraryItem
        {
            TripId = tripId,
            PlaceId = dto.PlaceId,
            DayNumber = dto.DayNumber,
            OrderIndex = nextOrder + 1,
            StartTime = ParseTime(dto.StartTime),
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim()
        };

        _db.ItineraryItems.Add(item);
        await _db.SaveChangesAsync();
        await _notifier.ItineraryChangedAsync(tripId, $"\"{place!.Name}\" mekanını {dto.DayNumber}. güne ekledi", User);

        var created = Finish(await QueryItems().Where(i => i.Id == item.Id).ToListAsync()).First();
        return CreatedAtAction(nameof(GetByTrip), new { tripId }, created);
    }

    // PUT: api/itinerary/12 — kartın saatini ve notunu günceller
    [HttpPut("itinerary/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, ItineraryUpdateDto dto)
    {
        var item = await _db.ItineraryItems.Include(i => i.Place).FirstOrDefaultAsync(i => i.Id == id);
        if (item is null)
            return NotFound(new { message = $"{id} numaralı plan kartı bulunamadı." });
        if (!await _access.CanEditAsync(item.TripId, User))
            return Forbid();

        item.StartTime = ParseTime(dto.StartTime);
        item.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        await _db.SaveChangesAsync();
        await _notifier.ItineraryChangedAsync(item.TripId, $"\"{item.Place.Name}\" kartını güncelledi", User);

        return NoContent();
    }

    // PUT: api/trips/5/itinerary/order — sürükle-bırak sonrası günleri ve sıraları kaydeder
    [HttpPut("trips/{tripId:int}/itinerary/order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reorder(int tripId, ItineraryReorderDto dto)
    {
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId);
        if (trip is null)
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (!await _access.CanEditAsync(tripId, User))
            return Forbid();

        var allIds = dto.Days.SelectMany(d => d.ItemIds).ToList();
        if (allIds.Count != allIds.Distinct().Count())
            ModelState.AddModelError(nameof(dto.Days), "Bir kart birden fazla güne konamaz.");
        if (dto.Days.Any(d => d.DayNumber > DayCount(trip)))
            ModelState.AddModelError(nameof(dto.Days), $"Bu gezi {DayCount(trip)} gün sürüyor.");

        var items = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && allIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id);
        if (items.Count != allIds.Distinct().Count())
            ModelState.AddModelError(nameof(dto.Days), "Kartlardan bazıları bu geziye ait değil.");
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        foreach (var day in dto.Days)
        {
            for (var index = 0; index < day.ItemIds.Count; index++)
            {
                var item = items[day.ItemIds[index]];
                item.DayNumber = day.DayNumber;
                item.OrderIndex = index;
            }
        }

        await _db.SaveChangesAsync();
        await _notifier.ItineraryChangedAsync(tripId, "planın sırasını değiştirdi", User);
        return NoContent();
    }

    // DELETE: api/itinerary/12 — kartı plandan çıkarır (mekan fikir havuzunda kalır)
    [HttpDelete("itinerary/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.ItineraryItems.Include(i => i.Place).FirstOrDefaultAsync(i => i.Id == id);
        if (item is null)
            return NotFound(new { message = $"{id} numaralı plan kartı bulunamadı." });
        if (!await _access.CanEditAsync(item.TripId, User))
            return Forbid();

        _db.ItineraryItems.Remove(item);
        await _db.SaveChangesAsync();
        await _notifier.ItineraryChangedAsync(item.TripId, $"\"{item.Place.Name}\" mekanını plandan çıkardı", User);

        return NoContent();
    }

    private static int DayCount(Trip trip) => trip.EndDate.DayNumber - trip.StartDate.DayNumber + 1;

    private static TimeOnly? ParseTime(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    private IQueryable<ItineraryRow> QueryItems() =>
        _db.ItineraryItems
            .AsNoTracking()
            .Select(i => new ItineraryRow
            {
                Id = i.Id,
                TripId = i.TripId,
                PlaceId = i.PlaceId,
                PlaceName = i.Place.Name,
                Category = i.Place.Category,
                Latitude = i.Place.Latitude,
                Longitude = i.Place.Longitude,
                DayNumber = i.DayNumber,
                OrderIndex = i.OrderIndex,
                StartTime = i.StartTime,
                Note = i.Note
            });

    // Saat "14:30" metnine, kategori Türkçe adına sorgudan sonra çevrilir
    private static List<ItineraryItemDto> Finish(List<ItineraryRow> rows) =>
        rows.Select(r => new ItineraryItemDto
        {
            Id = r.Id,
            TripId = r.TripId,
            PlaceId = r.PlaceId,
            PlaceName = r.PlaceName,
            Category = r.Category,
            CategoryName = r.Category.GetDisplayName(),
            Latitude = r.Latitude,
            Longitude = r.Longitude,
            DayNumber = r.DayNumber,
            OrderIndex = r.OrderIndex,
            StartTime = r.StartTime?.ToString("HH:mm", CultureInfo.InvariantCulture),
            Note = r.Note
        }).ToList();

    private sealed class ItineraryRow
    {
        public int Id { get; set; }
        public int TripId { get; set; }
        public int PlaceId { get; set; }
        public string PlaceName { get; set; } = string.Empty;
        public PlaceCategory Category { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public int DayNumber { get; set; }
        public int OrderIndex { get; set; }
        public TimeOnly? StartTime { get; set; }
        public string? Note { get; set; }
    }
}
