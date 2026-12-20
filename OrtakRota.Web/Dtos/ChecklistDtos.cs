using System.ComponentModel.DataAnnotations;

namespace OrtakRota.Web.Dtos;

// "Yanımıza Alınacaklar" listesindeki bir madde
public class ChecklistItemDto
{
    public int Id { get; set; }
    public int TripId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsDone { get; set; }

    // Maddeyi işaretleyen kişi (işaret kaldırılınca boş)
    public string? CheckedById { get; set; }
    public string? CheckedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Bir gezinin listesi: önce yapılmamış maddeler, sonra tamamlananlar
public class ChecklistDto
{
    public int TripId { get; set; }
    public int TotalCount { get; set; }
    public int DoneCount { get; set; }

    // Giriş yapan kullanıcı listeyi değiştirebilir mi? (Kurucu, Düzenleyici, Admin)
    public bool CanEdit { get; set; }
    public List<ChecklistItemDto> Items { get; set; } = new();
}

// Madde ekleme ve metnini güncelleme
public class ChecklistItemSaveDto
{
    [Required(ErrorMessage = "Madde metni zorunludur.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Madde 2-150 karakter arasında olmalıdır.")]
    public string Text { get; set; } = string.Empty;
}

// Maddeyi işaretleme ya da işaretini kaldırma
public class ChecklistToggleDto
{
    [Required(ErrorMessage = "Tamamlandı bilgisi zorunludur.")]
    public bool? IsDone { get; set; }
}
