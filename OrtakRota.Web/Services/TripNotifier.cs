using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using OrtakRota.Web.Data;
using OrtakRota.Web.Hubs;

namespace OrtakRota.Web.Services;

// API controller'larından çağrılır; olan değişikliği gezinin SignalR grubuna duyurur
public class TripNotifier
{
    private readonly IHubContext<TripHub> _hub;
    private readonly AppDbContext _db;

    public TripNotifier(IHubContext<TripHub> hub, AppDbContext db)
    {
        _hub = hub;
        _db = db;
    }

    // action: "added", "updated" veya "deleted"
    public async Task PlaceChangedAsync(int tripId, string action, int placeId, string placeName, ClaimsPrincipal user)
    {
        var userId = TripAccessService.GetUserId(user);
        var userName = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? "Bir üye";

        await _hub.Clients.Group(TripHub.GroupName(tripId)).SendAsync("PlaceChanged", new
        {
            action,
            placeId,
            placeName,
            userId,
            userName
        });
    }

    // Günlük planda bir değişiklik oldu (ekleme, sıralama, saat/not, silme)
    public async Task ItineraryChangedAsync(int tripId, string message, ClaimsPrincipal user)
    {
        var userId = TripAccessService.GetUserId(user);
        var userName = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? "Bir üye";

        await _hub.Clients.Group(TripHub.GroupName(tripId)).SendAsync("ItineraryChanged", new
        {
            userId,
            userName,
            message
        });
    }

    // Bütçede bir değişiklik oldu (harcama ekleme, güncelleme, silme)
    public async Task ExpenseChangedAsync(int tripId, string message, ClaimsPrincipal user)
    {
        var userId = TripAccessService.GetUserId(user);
        var userName = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? "Bir üye";

        await _hub.Clients.Group(TripHub.GroupName(tripId)).SendAsync("ExpenseChanged", new
        {
            userId,
            userName,
            message
        });
    }

    // "Yanımıza Alınacaklar" listesinde bir değişiklik oldu (ekleme, işaretleme, düzenleme, silme)
    public async Task ChecklistChangedAsync(int tripId, string message, ClaimsPrincipal user)
    {
        var userId = TripAccessService.GetUserId(user);
        var userName = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? "Bir üye";

        await _hub.Clients.Group(TripHub.GroupName(tripId)).SendAsync("ChecklistChanged", new
        {
            userId,
            userName,
            message
        });
    }

    public async Task VoteChangedAsync(int tripId, int placeId, int score, int voteCount, ClaimsPrincipal user)
    {
        await _hub.Clients.Group(TripHub.GroupName(tripId)).SendAsync("VoteChanged", new
        {
            placeId,
            score,
            voteCount,
            userId = TripAccessService.GetUserId(user)
        });
    }
}
