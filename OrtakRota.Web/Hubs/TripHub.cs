using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using OrtakRota.Web.Services;

namespace OrtakRota.Web.Hubs;

// Anlık güncelleme merkezi: her gezi için ayrı bir SignalR grubu ("trip-5" gibi) tutulur.
// Tarayıcı Fikir Havuzu sayfasını açınca JoinTrip ile o gezinin grubuna katılır;
// sunucu bir değişiklik olduğunda yalnızca o gruptaki bağlantılara mesaj gönderir.
[Authorize]
public class TripHub : Hub
{
    private readonly TripAccessService _access;

    public TripHub(TripAccessService access)
    {
        _access = access;
    }

    public static string GroupName(int tripId) => $"trip-{tripId}";

    // Yalnızca gezinin üyeleri (ve Admin) gruba katılabilir
    public async Task<bool> JoinTrip(int tripId)
    {
        if (Context.User is null || !await _access.CanViewAsync(tripId, Context.User))
            return false;

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(tripId));
        return true;
    }

    public Task LeaveTrip(int tripId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(tripId));
}
