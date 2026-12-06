using System.ComponentModel.DataAnnotations;

namespace OrtakRota.Api.Dtos;

// API'den dönen harcama bilgisi
public class ExpenseDto
{
    public int Id { get; set; }
    public int TripId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string PaidById { get; set; } = string.Empty;
    public string PaidByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // Harcamanın kişilere düşen payları (toplamı Amount'a eşittir)
    public List<ExpenseShareDto> Shares { get; set; } = new();

    // Giriş yapan kullanıcı bu harcamayı düzenleyip silebilir mi?
    public bool CanEdit { get; set; }
}

public class ExpenseShareDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public decimal ShareAmount { get; set; }
}

// Harcama eklerken ve güncellerken istemciden gelen veri.
// Shares verilirse kişi kişi tutar kullanılır; verilmezse tutar ParticipantIds arasında eşit bölünür
// (ParticipantIds de boşsa gezinin tüm üyeleri arasında).
public class ExpenseSaveDto : IValidatableObject
{
    [Required(ErrorMessage = "Açıklama zorunludur.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Açıklama 2-150 karakter arasında olmalıdır.")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tutar zorunludur.")]
    [Range(0.01, 1_000_000, ErrorMessage = "Tutar 0,01 ile 1.000.000 arasında olmalıdır.")]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Tarih zorunludur.")]
    public DateOnly? Date { get; set; }

    // Ödeyen kişi; boş bırakılırsa harcamayı giren kullanıcı
    public string? PaidById { get; set; }

    public List<string>? ParticipantIds { get; set; }

    public List<ExpenseShareInputDto>? Shares { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount.HasValue && decimal.Round(Amount.Value, 2) != Amount.Value)
            yield return new ValidationResult("Tutar en fazla 2 ondalık basamak içerebilir.", new[] { nameof(Amount) });

        if (Shares is { Count: > 0 })
        {
            if (Shares.Select(s => s.UserId).Distinct().Count() != Shares.Count)
                yield return new ValidationResult("Bir kişi paylarda yalnızca bir kez yer alabilir.", new[] { nameof(Shares) });

            if (Amount.HasValue && Shares.Sum(s => s.Amount ?? 0) != Amount.Value)
                yield return new ValidationResult("Payların toplamı harcama tutarına eşit olmalıdır.", new[] { nameof(Shares) });
        }
    }
}

public class ExpenseShareInputDto
{
    [Required(ErrorMessage = "Kullanıcı zorunludur.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Pay tutarı zorunludur.")]
    [Range(0, 1_000_000, ErrorMessage = "Pay tutarı 0 ile 1.000.000 arasında olmalıdır.")]
    public decimal? Amount { get; set; }
}

// Kişi başı borç özeti
public class ExpenseSummaryDto
{
    public int TripId { get; set; }
    public decimal TotalAmount { get; set; }
    public int ExpenseCount { get; set; }
    public List<MemberBalanceDto> Members { get; set; } = new();

    // Herkesin hesabını kapatmak için yapılması gereken ödemeler (en az sayıda)
    public List<SettlementDto> Settlements { get; set; } = new();
}

public class MemberBalanceDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;

    // Bu kişinin cebinden çıkan toplam
    public decimal Paid { get; set; }

    // Bu kişiye düşen payların toplamı
    public decimal Owed { get; set; }

    // Paid - Owed: artıysa alacaklı, eksiyse borçlu
    public decimal Balance { get; set; }
}

public class SettlementDto
{
    public string FromUserId { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public string ToUserId { get; set; } = string.Empty;
    public string ToName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}
