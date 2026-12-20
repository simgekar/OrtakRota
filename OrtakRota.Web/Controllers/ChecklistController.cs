using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Web.Data;
using OrtakRota.Web.Services;
using OrtakRota.Web.ViewModels;

namespace OrtakRota.Web.Controllers;

[Authorize]
[ApiExplorerSettings(IgnoreApi = true)]
public class ChecklistController : Controller
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;

    public ChecklistController(AppDbContext db, TripAccessService access)
    {
        _db = db;
        _access = access;
    }

    // GET: /Trips/5/Liste
    [HttpGet("Trips/{tripId:int}/Liste")]
    public async Task<IActionResult> Index(int tripId)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .Where(t => t.Id == tripId)
            .Select(t => new { t.Name, t.StartDate, t.EndDate })
            .FirstOrDefaultAsync();

        if (trip is null)
            return NotFound();
        if (!await _access.CanViewAsync(tripId, User))
            return Forbid();

        return View(new ChecklistPageViewModel
        {
            TripId = tripId,
            TripName = trip.Name,
            StartDate = trip.StartDate,
            EndDate = trip.EndDate,
            CanEdit = await _access.CanEditAsync(tripId, User),
            CurrentUserId = TripAccessService.GetUserId(User)
        });
    }
}
