namespace OrtakRota.Web.ViewModels;

// Günlük Plan sayfası: kartlar JavaScript ile API'den yüklenir,
// sayfa yalnızca gezinin tarihlerini ve kullanıcının yetkisini taşır
public class ItineraryPageViewModel
{
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool CanEdit { get; set; }

    public int DayCount => EndDate.DayNumber - StartDate.DayNumber + 1;

    public DateOnly DateOfDay(int dayNumber) => StartDate.AddDays(dayNumber - 1);
}
