using System.Globalization;
using System.Text.RegularExpressions;

namespace OrtakRota.Web.Services;

// Kullanıcıların yazdığı metinleri (mekan adı ve notu, harcama açıklaması, liste maddesi)
// yönetici için ön elemeden geçirir. Metni değiştirmez ya da engellemez;
// yalnızca "neden incelenmeli" sorusuna Türkçe gerekçeler döndürür.
// Saf bir sınıftır (veritabanı kullanmaz), bu yüzden birim testleriyle doğrulanır.
public static partial class ContentModeration
{
    public const string ReasonLink = "Bağlantı içeriyor";
    public const string ReasonPhone = "Telefon numarası içeriyor";
    public const string ReasonEmail = "E-posta adresi içeriyor";
    public const string ReasonBadWord = "Uygunsuz kelime";
    public const string ReasonShouting = "Tamamı büyük harf";
    public const string ReasonRepeated = "Aynı karakter art arda tekrarlanıyor";

    private static readonly CultureInfo Turkish = new("tr-TR");

    // Kısa ve örnek amaçlı bir liste; gerçek bir sistemde yapılandırmadan okunur
    private static readonly string[] BadWords =
    {
        "aptal", "salak", "gerizekalı", "geri zekalı", "mal herif", "dangalak", "ahmak", "şerefsiz"
    };

    [GeneratedRegex(@"(https?://|www\.)\S+|\b[\w-]+\.(com|net|org|io|xyz|info|com\.tr|tk|ru)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"\b[\w.+-]+@[\w-]+\.[\w.]+\b")]
    private static partial Regex EmailRegex();

    // 05xx xxx xx xx, +90 5xx..., 0 212 ... gibi 10-12 haneli numaralar (araya boşluk, tire, nokta girebilir)
    [GeneratedRegex(@"(?<!\d)(\+?\d[\s.-]?){10,12}(?!\d)")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"(.)\1{4,}")]
    private static partial Regex RepeatedRegex();

    // Metni inceler; sorun yoksa boş liste döner
    public static IReadOnlyList<string> Check(string? text)
    {
        var reasons = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
            return reasons;

        // E-posta, bağlantı kontrolünden önce bakılır: "ali@site.com" bağlantı değil e-posta sayılır
        var withoutEmails = EmailRegex().Replace(text, " ");
        if (withoutEmails != text)
            reasons.Add(ReasonEmail);
        if (LinkRegex().IsMatch(withoutEmails))
            reasons.Add(ReasonLink);
        if (PhoneRegex().IsMatch(text))
            reasons.Add(ReasonPhone);
        if (ContainsBadWord(text))
            reasons.Add(ReasonBadWord);
        if (IsShouting(text))
            reasons.Add(ReasonShouting);
        if (RepeatedRegex().IsMatch(text))
            reasons.Add(ReasonRepeated);

        return reasons;
    }

    public static bool IsFlagged(string? text) => Check(text).Count > 0;

    // Türkçe küçük harfe çevirerek kelime sınırlarına bakar ("İ" -> "i", "I" -> "ı").
    // "Malatya" içinde "mal" geçtiği için yanlış alarm vermesin diye tam kelime aranır.
    private static bool ContainsBadWord(string text)
    {
        var lower = text.ToLower(Turkish);
        return BadWords.Any(word => Regex.IsMatch(lower, $@"(?<!\p{{L}}){Regex.Escape(word)}(?!\p{{L}})"));
    }

    // En az 8 harf ve harflerin tamamı büyük ("KAPADOKYA BALON TURU!!!" gibi)
    private static bool IsShouting(string text)
    {
        var letters = text.Where(char.IsLetter).ToList();
        return letters.Count >= 8 && letters.All(char.IsUpper);
    }
}
