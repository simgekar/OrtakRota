namespace OrtakRota.Web.ViewModels;

// Bütçe sayfası: harcamalar ve borç özeti JavaScript ile API'den yüklenir;
// sayfa gezinin tarihlerini, üyelerini ve kullanıcının yetkisini taşır
public class ExpensesPageViewModel
{
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool CanEdit { get; set; }
    public string CurrentUserId { get; set; } = string.Empty;
    public List<ExpenseMemberOption> Members { get; set; } = new();

    // Yeni harcamanın varsayılan tarihi: gezi sürüyorsa bugün, değilse gezinin ilk günü
    public DateOnly DefaultDate
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            return today >= StartDate && today <= EndDate ? today : StartDate;
        }
    }
}

public class ExpenseMemberOption
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
}
