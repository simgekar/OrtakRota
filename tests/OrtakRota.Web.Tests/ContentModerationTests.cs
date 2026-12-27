using OrtakRota.Web.Services;

namespace OrtakRota.Web.Tests;

// Yönetici panelindeki içerik denetiminin kullandığı ContentModeration için birim testleri
public class ContentModerationTests
{
    [Theory]
    [InlineData("Ayasofya")]
    [InlineData("Akşam yemeği")]
    [InlineData("Pasaport / kimlik")]
    [InlineData("Malatya kayısısı al")]          // "mal" geçiyor ama tek başına kelime değil
    [InlineData("3 kişilik müze bileti 750 TL")]
    [InlineData("Uçuş 06.12.2026 saat 09:30")]  // tarih ve saat telefon numarası sanılmamalı
    [InlineData("ATM")]                          // kısa kısaltmalar "bağırma" sayılmaz
    [InlineData("")]
    public void TemizMetinIsaretlenmez(string text)
    {
        Assert.Empty(ContentModeration.Check(text));
        Assert.False(ContentModeration.IsFlagged(text));
    }

    [Fact]
    public void BosMetinIsaretlenmez()
    {
        Assert.Empty(ContentModeration.Check(null));
    }

    [Theory]
    [InlineData("Bilet için https://ucuz-bilet.example adresine bakın")]
    [InlineData("www.kampanya.com")]
    [InlineData("indirim için superfirsat.xyz")]
    public void BaglantiYakalanir(string text)
    {
        Assert.Contains(ContentModeration.ReasonLink, ContentModeration.Check(text));
    }

    [Theory]
    [InlineData("Rezervasyon: 0532 123 45 67")]
    [InlineData("+90 532 123 45 67 arayın")]
    [InlineData("05321234567")]
    public void TelefonNumarasiYakalanir(string text)
    {
        Assert.Contains(ContentModeration.ReasonPhone, ContentModeration.Check(text));
    }

    [Fact]
    public void EpostaBaglantiDegilEpostaSayilir()
    {
        var reasons = ContentModeration.Check("Bilgi: rehber@ornek.com");

        Assert.Contains(ContentModeration.ReasonEmail, reasons);
        Assert.DoesNotContain(ContentModeration.ReasonLink, reasons);
    }

    [Theory]
    [InlineData("aptal mekan")]
    [InlineData("Bu ne SALAK bir plan")]        // büyük harfle yazılsa da yakalanır
    [InlineData("GERİZEKALI")]                   // Türkçe büyük "İ" doğru küçültülür
    [InlineData("tam bir geri zekalı işi")]
    public void UygunsuzKelimeYakalanir(string text)
    {
        Assert.Contains(ContentModeration.ReasonBadWord, ContentModeration.Check(text));
    }

    [Fact]
    public void TamamiBuyukHarfYakalanir()
    {
        Assert.Contains(ContentModeration.ReasonShouting, ContentModeration.Check("HERKES BURAYA GELSİN!!"));
    }

    [Fact]
    public void TekrarlananKarakterYakalanir()
    {
        Assert.Contains(ContentModeration.ReasonRepeated, ContentModeration.Check("süperrrrrr"));
    }

    [Fact]
    public void BirdenFazlaGerekceBirlikteDoner()
    {
        var reasons = ContentModeration.Check("SALAK FIRSAT WWW.BEDAVA.COM 0532 123 45 67");

        Assert.Contains(ContentModeration.ReasonBadWord, reasons);
        Assert.Contains(ContentModeration.ReasonShouting, reasons);
        Assert.Contains(ContentModeration.ReasonLink, reasons);
        Assert.Contains(ContentModeration.ReasonPhone, reasons);
    }
}
