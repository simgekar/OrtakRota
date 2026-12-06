using System.ComponentModel.DataAnnotations;
using OrtakRota.Web.Models;

namespace OrtakRota.Web.Dtos;

// API'den dönen günlük plan kartı
public class ItineraryItemDto
{
    public int Id { get; set; }
    public int TripId { get; set; }
    public int PlaceId { get; set; }
    public string PlaceName { get; set; } = string.Empty;
    public PlaceCategory Category { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int DayNumber { get; set; }
    public int OrderIndex { get; set; }
    public string? StartTime { get; set; } // "14:30" biçiminde
    public string? Note { get; set; }
}

// Bir mekanı bir güne eklerken gelen veri
public class ItineraryCreateDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir mekan seçin.")]
    public int PlaceId { get; set; }

    [Range(1, 60, ErrorMessage = "Gün numarası 1 ile 60 arasında olmalıdır.")]
    public int DayNumber { get; set; }

    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:dd biçiminde olmalıdır (örn. 14:30).")]
    public string? StartTime { get; set; }

    [StringLength(250, ErrorMessage = "Not en fazla 250 karakter olabilir.")]
    public string? Note { get; set; }
}

// Kartın saatini ve notunu güncellerken gelen veri
public class ItineraryUpdateDto
{
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:dd biçiminde olmalıdır (örn. 14:30).")]
    public string? StartTime { get; set; }

    [StringLength(250, ErrorMessage = "Not en fazla 250 karakter olabilir.")]
    public string? Note { get; set; }
}

// Sürükle-bırak sonrası: hangi günde hangi kartlar hangi sırada
public class ItineraryReorderDto
{
    [Required(ErrorMessage = "Gün listesi zorunludur.")]
    [MinLength(1, ErrorMessage = "En az bir gün gönderilmelidir.")]
    public List<ItineraryDayOrderDto> Days { get; set; } = new();
}

public class ItineraryDayOrderDto
{
    [Range(1, 60, ErrorMessage = "Gün numarası 1 ile 60 arasında olmalıdır.")]
    public int DayNumber { get; set; }

    public List<int> ItemIds { get; set; } = new();
}
