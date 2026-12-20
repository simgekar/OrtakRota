using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Api.Dtos;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Controllers;

// Günlük plan: fikir havuzundaki mekanların gezinin günlerine sıralı olarak yerleştirilmesi
[ApiController]
[Route("api")]
[Produces("application/json")]
[Authorize]
public class ItineraryController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;

    public ItineraryController(AppDbContext db, TripAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Gezinin gün gün planı</summary>
    /// <remarks>GET: api/trips/5/itinerary  — gezinin tüm günleri, her gün kendi sırasıyla (boş günler dahil)</remarks>
    [HttpGet("trips/{tripId:int}/itinerary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryDto>> Get(int tripId)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId);
        if (role is null || trip is null)
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });

        var items = await _db.ItineraryItems
            .AsNoTracking()
            .Where(i => i.TripId == tripId)
            .OrderBy(i => i.DayNumber)
            .ThenBy(i => i.OrderIndex)
            .Select(i => new
            {
                i.Id,
                i.DayNumber,
                i.OrderIndex,
                i.StartTime,
                i.Note,
                i.PlaceId,
                PlaceName = i.Place.Name,
                PlaceCategory = i.Place.Category,
                i.Place.Latitude,
                i.Place.Longitude
            })
            .ToListAsync();

        var dayCount = TripDayCount(trip);
        // Gezi tarihleri sonradan kısaltılmışsa dışarıda kalan günlerdeki kayıtlar da gösterilir
        var lastDay = Math.Max(dayCount, items.Count == 0 ? 0 : items.Max(i => i.DayNumber));

        var result = new ItineraryDto
        {
            TripId = trip.Id,
            TripName = trip.Name,
            StartDate = trip.StartDate,
            DayCount = dayCount,
            CanEdit = role >= TripRole.Editor,
            Days = Enumerable.Range(1, lastDay).Select(day => new ItineraryDayDto
            {
                DayNumber = day,
                Date = trip.StartDate.AddDays(day - 1),
                Items = items
                    .Where(i => i.DayNumber == day)
                    .Select(i => new ItineraryItemDto
                    {
                        Id = i.Id,
                        DayNumber = i.DayNumber,
                        OrderIndex = i.OrderIndex,
                        StartTime = FormatTime(i.StartTime),
                        Note = i.Note,
                        PlaceId = i.PlaceId,
                        PlaceName = i.PlaceName,
                        PlaceCategory = i.PlaceCategory,
                        Latitude = i.Latitude,
                        Longitude = i.Longitude
                    })
                    .ToList()
            }).ToList()
        };

        return Ok(result);
    }

    /// <summary>Mekanı bir günün planına ekler (Kurucu / Düzenleyici)</summary>
    /// <remarks>POST: api/trips/5/itinerary  — mekanı seçilen günün sonuna ekler (Kurucu ve Düzenleyici)</remarks>
    [HttpPost("trips/{tripId:int}/itinerary")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryItemDto>> Create(int tripId, ItineraryItemCreateDto dto)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId);
        if (role is null || trip is null)
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        if (!await _db.Places.AnyAsync(p => p.Id == dto.PlaceId && p.TripId == tripId))
            return BadRequest(new { message = "Seçilen mekan bu gezinin fikir havuzunda değil." });

        var dayError = ValidateDay(trip, dto.DayNumber!.Value);
        if (dayError is not null)
            return BadRequest(new { message = dayError });

        var item = new ItineraryItem
        {
            TripId = tripId,
            PlaceId = dto.PlaceId!.Value,
            DayNumber = dto.DayNumber.Value,
            OrderIndex = await NextOrderIndexAsync(tripId, dto.DayNumber.Value),
            StartTime = ParseTime(dto.StartTime),
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim()
        };

        _db.ItineraryItems.Add(item);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(Get), new { tripId }, await LoadItemAsync(item.Id));
    }

    /// <summary>Plan öğesinin gününü, saatini veya notunu değiştirir</summary>
    /// <remarks>PUT: api/itinerary/7  — gününü, saatini veya notunu değiştirir; başka güne taşınırsa o günün sonuna eklenir</remarks>
    [HttpPut("itinerary/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryItemDto>> Update(int id, ItineraryItemUpdateDto dto)
    {
        var item = await _db.ItineraryItems.Include(i => i.Trip).FirstOrDefaultAsync(i => i.Id == id);
        var role = item is null ? null : await _access.GetRoleAsync(item.TripId, User);
        if (item is null || role is null)
            return NotFound(new { message = $"{id} numaralı plan kaydı bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var newDay = dto.DayNumber!.Value;
        if (newDay != item.DayNumber)
        {
            var dayError = ValidateDay(item.Trip, newDay);
            if (dayError is not null)
                return BadRequest(new { message = dayError });

            var oldDay = item.DayNumber;
            item.DayNumber = newDay;
            item.OrderIndex = await NextOrderIndexAsync(item.TripId, newDay);
            await _db.SaveChangesAsync();
            await RenumberAsync(item.TripId, oldDay);
        }

        item.StartTime = ParseTime(dto.StartTime);
        item.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        await _db.SaveChangesAsync();

        return Ok(await LoadItemAsync(item.Id));
    }

    /// <summary>Mekanı plandan çıkarır</summary>
    /// <remarks>DELETE: api/itinerary/7  — plandan çıkarır (mekan fikir havuzunda kalır)</remarks>
    [HttpDelete("itinerary/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.ItineraryItems.FirstOrDefaultAsync(i => i.Id == id);
        var role = item is null ? null : await _access.GetRoleAsync(item.TripId, User);
        if (item is null || role is null)
            return NotFound(new { message = $"{id} numaralı plan kaydı bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        _db.ItineraryItems.Remove(item);
        await _db.SaveChangesAsync();
        await RenumberAsync(item.TripId, item.DayNumber);

        return NoContent();
    }

    /// <summary>Bir günün sırasını yeniden düzenler</summary>
    /// <remarks>PUT: api/trips/5/itinerary/days/2/order  { "itemIds": [12, 9, 15] }  — günün yeni sırası</remarks>
    [HttpPut("trips/{tripId:int}/itinerary/days/{dayNumber:int}/order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reorder(int tripId, int dayNumber, ItineraryReorderDto dto)
    {
        var role = await _access.GetRoleAsync(tripId, User);
        if (role is null || !await _db.Trips.AnyAsync(t => t.Id == tripId))
            return NotFound(new { message = $"{tripId} numaralı gezi bulunamadı." });
        if (role < TripRole.Editor)
            return Forbid();

        var items = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && i.DayNumber == dayNumber)
            .ToListAsync();

        // Gönderilen liste, o günün kayıtlarının tamamı olmalı (eksik ya da fazla kimlik olmamalı)
        var sameSet = items.Count == dto.ItemIds.Count
                      && dto.ItemIds.Distinct().Count() == dto.ItemIds.Count
                      && items.All(i => dto.ItemIds.Contains(i.Id));
        if (!sameSet)
            return BadRequest(new { message = "Sıralama listesi, bu günün plan kayıtlarının tamamını içermelidir." });

        foreach (var item in items)
            item.OrderIndex = dto.ItemIds.IndexOf(item.Id);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static int TripDayCount(Trip trip) => trip.EndDate.DayNumber - trip.StartDate.DayNumber + 1;

    private static string? ValidateDay(Trip trip, int dayNumber)
    {
        var dayCount = TripDayCount(trip);
        return dayNumber < 1 || dayNumber > dayCount
            ? $"Gün numarası 1 ile {dayCount} arasında olmalıdır (gezi {dayCount} gün)."
            : null;
    }

    private async Task<int> NextOrderIndexAsync(int tripId, int dayNumber)
    {
        var last = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && i.DayNumber == dayNumber)
            .MaxAsync(i => (int?)i.OrderIndex);
        return (last ?? -1) + 1;
    }

    // Bir kayıt çıkınca o günün sıra numaraları 0, 1, 2... olacak şekilde yeniden düzenlenir
    private async Task RenumberAsync(int tripId, int dayNumber)
    {
        var items = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && i.DayNumber == dayNumber)
            .OrderBy(i => i.OrderIndex)
            .ToListAsync();

        for (var index = 0; index < items.Count; index++)
            items[index].OrderIndex = index;

        await _db.SaveChangesAsync();
    }

    private async Task<ItineraryItemDto?> LoadItemAsync(int id)
    {
        var item = await _db.ItineraryItems
            .AsNoTracking()
            .Include(i => i.Place)
            .FirstOrDefaultAsync(i => i.Id == id);

        return item is null
            ? null
            : new ItineraryItemDto
            {
                Id = item.Id,
                DayNumber = item.DayNumber,
                OrderIndex = item.OrderIndex,
                StartTime = FormatTime(item.StartTime),
                Note = item.Note,
                PlaceId = item.PlaceId,
                PlaceName = item.Place.Name,
                PlaceCategory = item.Place.Category,
                Latitude = item.Place.Latitude,
                Longitude = item.Place.Longitude
            };
    }

    private static TimeOnly? ParseTime(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    private static string? FormatTime(TimeOnly? value) =>
        value?.ToString("HH:mm", CultureInfo.InvariantCulture);
}
