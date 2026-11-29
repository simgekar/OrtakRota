using System.ComponentModel.DataAnnotations;
using OrtakRota.Web.Models;

namespace OrtakRota.Api.Dtos;

// Bir gezinin gün gün planı
public class ItineraryDto
{
    public int TripId { get; set; }
    public string TripName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public int DayCount { get; set; }

    // Giriş yapan kullanıcı planı değiştirebilir mi? (Kurucu ve Düzenleyici)
    public bool CanEdit { get; set; }

    public List<ItineraryDayDto> Days { get; set; } = new();
}

public class ItineraryDayDto
{
    public int DayNumber { get; set; }
    public DateOnly Date { get; set; }
    public List<ItineraryItemDto> Items { get; set; } = new();
}

public class ItineraryItemDto
{
    public int Id { get; set; }
    public int DayNumber { get; set; }
    public int OrderIndex { get; set; }

    // "09:30" biçiminde; saat verilmediyse null
    public string? StartTime { get; set; }
    public string? Note { get; set; }

    public int PlaceId { get; set; }
    public string PlaceName { get; set; } = string.Empty;
    public PlaceCategory PlaceCategory { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

// Plana mekan eklerken
public class ItineraryItemCreateDto
{
    [Required(ErrorMessage = "Mekan seçilmelidir.")]
    public int? PlaceId { get; set; }

    [Required(ErrorMessage = "Gün seçilmelidir.")]
    [Range(1, 60, ErrorMessage = "Gün numarası 1 ile 60 arasında olmalıdır.")]
    public int? DayNumber { get; set; }

    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:dd biçiminde olmalıdır (ör. 09:30).")]
    public string? StartTime { get; set; }

    [StringLength(250, ErrorMessage = "Not en fazla 250 karakter olabilir.")]
    public string? Note { get; set; }
}

// Plandaki bir kaydın gününü, saatini veya notunu değiştirirken
public class ItineraryItemUpdateDto
{
    [Required(ErrorMessage = "Gün seçilmelidir.")]
    [Range(1, 60, ErrorMessage = "Gün numarası 1 ile 60 arasında olmalıdır.")]
    public int? DayNumber { get; set; }

    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:dd biçiminde olmalıdır (ör. 09:30).")]
    public string? StartTime { get; set; }

    [StringLength(250, ErrorMessage = "Not en fazla 250 karakter olabilir.")]
    public string? Note { get; set; }
}

// Bir günün kayıtlarının yeni sırası (kimlikler yukarıdan aşağıya)
public class ItineraryReorderDto
{
    [Required(ErrorMessage = "Sıralama listesi zorunludur.")]
    [MinLength(1, ErrorMessage = "Sıralama listesi boş olamaz.")]
    public List<int> ItemIds { get; set; } = new();
}
