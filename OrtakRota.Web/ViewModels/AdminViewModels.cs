using OrtakRota.Web.Models;

namespace OrtakRota.Web.ViewModels;

// Yönetici paneli özet sayfası
public class AdminDashboardViewModel
{
    public int UserCount { get; set; }
    public int AdminCount { get; set; }
    public int LockedCount { get; set; }
    public int TripCount { get; set; }
    public int ActiveTripCount { get; set; }
    public int UpcomingTripCount { get; set; }
    public int PlaceCount { get; set; }
    public int VoteCount { get; set; }
    public int ItineraryItemCount { get; set; }
    public int ExpenseCount { get; set; }
    public decimal ExpenseTotal { get; set; }
    public int ChecklistCount { get; set; }
    public int ChecklistDoneCount { get; set; }

    // İçerik denetiminde şüpheli işaretlenen metin sayısı
    public int FlaggedCount { get; set; }

    public List<AdminUserRow> RecentUsers { get; set; } = new();
    public List<AdminTripRow> RecentTrips { get; set; } = new();
    public List<AdminBusyTripRow> BusiestTrips { get; set; } = new();
    public List<AdminActivityDay> Activity { get; set; } = new();

    // Grafikte en uzun çubuğun yüksekliği bu değere göre ölçeklenir
    public int ActivityMax => Math.Max(1, Activity.Select(a => a.Total).DefaultIfEmpty(0).Max());

    public int ChecklistPercent => ChecklistCount == 0 ? 0 : (int)Math.Round(ChecklistDoneCount * 100.0 / ChecklistCount);
}

// Son 14 günün bir günü
public class AdminActivityDay
{
    public DateOnly Date { get; set; }
    public int Users { get; set; }
    public int Trips { get; set; }
    public int Places { get; set; }
    public int Expenses { get; set; }
    public int Total => Users + Trips + Places + Expenses;
}

// En hareketli geziler (mekan + harcama + plan + liste maddesi sayısına göre)
public class AdminBusyTripRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public int PlaceCount { get; set; }
    public int ExpenseCount { get; set; }
    public int ItineraryCount { get; set; }
    public int ChecklistCount { get; set; }
    public int Total => PlaceCount + ExpenseCount + ItineraryCount + ChecklistCount;
}

// İçerik denetimi: kullanıcıların yazdığı her metin tek tip satır olarak listelenir
public class AdminContentRow
{
    public const string PlaceType = "place";
    public const string ExpenseType = "expense";
    public const string ChecklistType = "checklist";

    public string Type { get; set; } = string.Empty;
    public int Id { get; set; }
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;

    // Mekanı ekleyen ya da harcamayı ödeyen kişi (liste maddelerinde boş)
    public string AuthorName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // ContentModeration'ın bulduğu gerekçeler; boşsa içerik temiz
    public List<string> Reasons { get; set; } = new();

    public string TypeName => Type switch
    {
        PlaceType => "Mekan",
        ExpenseType => "Harcama",
        ChecklistType => "Liste maddesi",
        _ => Type
    };

    public string TypeIcon => Type switch
    {
        PlaceType => "bi-geo-alt",
        ExpenseType => "bi-wallet2",
        ChecklistType => "bi-bag-check",
        _ => "bi-question"
    };
}

public class AdminContentViewModel
{
    public string? Type { get; set; }
    public bool OnlyFlagged { get; set; }
    public string? Query { get; set; }
    public int TotalCount { get; set; }
    public int FlaggedCount { get; set; }
    public List<AdminContentRow> Rows { get; set; } = new();
}

public class AdminUserRow
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool IsLocked { get; set; }
    public int TripCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminTripRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int MemberCount { get; set; }
    public int PlaceCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminPlaceRow
{
    public int Id { get; set; }
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public PlaceCategory Category { get; set; }
    public string AddedByName { get; set; } = string.Empty;
    public int Score { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Mekanlar sayfası: liste + gezi filtresi
public class AdminPlacesViewModel
{
    public int? TripId { get; set; }
    public string? Query { get; set; }
    public List<AdminPlaceRow> Places { get; set; } = new();
    public List<AdminTripOption> Trips { get; set; } = new();
}

public class AdminTripOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
