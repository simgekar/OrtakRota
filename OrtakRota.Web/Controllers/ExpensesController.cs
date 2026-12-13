using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Web.Data;
using OrtakRota.Web.Services;
using OrtakRota.Web.ViewModels;

namespace OrtakRota.Web.Controllers;

[Authorize]
[ApiExplorerSettings(IgnoreApi = true)]
public class ExpensesController : Controller
{
    private readonly AppDbContext _db;
    private readonly TripAccessService _access;

    public ExpensesController(AppDbContext db, TripAccessService access)
    {
        _db = db;
        _access = access;
    }

    // GET: /Trips/5/Butce
    [HttpGet("Trips/{tripId:int}/Butce")]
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

        // Formda "kim ödedi" ve "kimler arasında bölünsün" seçenekleri için gezinin üyeleri
        var members = await _db.TripMembers
            .AsNoTracking()
            .Where(m => m.TripId == tripId)
            .OrderBy(m => m.User.FullName)
            .Select(m => new ExpenseMemberOption { UserId = m.UserId, FullName = m.User.FullName })
            .ToListAsync();

        return View(new ExpensesPageViewModel
        {
            TripId = tripId,
            TripName = trip.Name,
            StartDate = trip.StartDate,
            EndDate = trip.EndDate,
            CanEdit = await _access.CanEditAsync(tripId, User),
            CurrentUserId = TripAccessService.GetUserId(User),
            Members = members
        });
    }
}
