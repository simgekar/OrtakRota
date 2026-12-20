namespace OrtakRota.Web.ViewModels;

// "Yanımıza Alınacaklar" sayfası: maddeler JavaScript ile API'den yüklenir,
// sayfa yalnızca gezinin adını, tarihlerini ve kullanıcının yetkisini taşır
public class ChecklistPageViewModel
{
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool CanEdit { get; set; }
    public string CurrentUserId { get; set; } = string.Empty;

    // Gezinin başlamasına kaç gün kaldı (başladıysa ya da bittiyse null)
    public int? DaysUntilStart
    {
        get
        {
            var days = StartDate.DayNumber - DateOnly.FromDateTime(DateTime.Today).DayNumber;
            return days > 0 ? days : null;
        }
    }
}
