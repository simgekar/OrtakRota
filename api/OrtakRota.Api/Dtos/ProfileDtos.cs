using System.ComponentModel.DataAnnotations;

namespace OrtakRota.Api.Dtos;

/// <summary>Giriş yapan kullanıcının profili ve uygulamadaki özet sayıları</summary>
public class ProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public DateTime CreatedAt { get; set; }

    /// <summary>Üyesi olduğu gezi sayısı</summary>
    public int TripCount { get; set; }

    /// <summary>Kurucusu olduğu gezi sayısı</summary>
    public int OwnedTripCount { get; set; }

    /// <summary>Fikir havuzlarına eklediği mekan sayısı</summary>
    public int PlaceCount { get; set; }

    /// <summary>Ödediği harcama sayısı ve toplamı</summary>
    public int PaidExpenseCount { get; set; }
    public decimal TotalPaid { get; set; }
}

/// <summary>Profil bilgisini güncelleme</summary>
public class UpdateProfileDto
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Ad soyad 3-100 karakter arasında olmalıdır.")]
    public string FullName { get; set; } = string.Empty;
}

/// <summary>Şifre değiştirme</summary>
public class ChangePasswordDto
{
    [Required(ErrorMessage = "Mevcut şifre zorunludur.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Yeni şifre en az 6 karakter olmalıdır.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre tekrarı zorunludur.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Yeni şifreler eşleşmiyor.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
