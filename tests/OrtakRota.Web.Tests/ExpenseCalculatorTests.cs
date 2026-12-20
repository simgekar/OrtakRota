using OrtakRota.Web.Dtos;
using OrtakRota.Web.Services;

namespace OrtakRota.Web.Tests;

// Harcama bölüşümü (SplitEqually) ve borç hesabı (Settle) için birim testleri
public class ExpenseCalculatorTests
{
    private static MemberBalanceDto Balance(string name, decimal amount) =>
        new() { UserId = name, FullName = name, Balance = amount };

    // Ödemeleri bakiyelere uygular; doğru bir hesaplaşmadan sonra herkesin bakiyesi 0 olmalı
    private static Dictionary<string, decimal> Apply(IEnumerable<MemberBalanceDto> balances, IEnumerable<SettlementDto> settlements)
    {
        var result = balances.ToDictionary(b => b.UserId, b => b.Balance);
        foreach (var s in settlements)
        {
            result[s.FromUserId] += s.Amount;
            result[s.ToUserId] -= s.Amount;
        }
        return result;
    }

    // ---------- SplitEqually ----------

    [Fact]
    public void SplitEqually_BolunemeyenKurusIlkKisilereEklenir()
    {
        var shares = ExpenseCalculator.SplitEqually(100m, new[] { "ali", "ayse", "can" });

        Assert.Equal(33.34m, shares["ali"]);
        Assert.Equal(33.33m, shares["ayse"]);
        Assert.Equal(33.33m, shares["can"]);
    }

    [Fact]
    public void SplitEqually_TamBolunenTutarEsitDagitilir()
    {
        var shares = ExpenseCalculator.SplitEqually(900m, new[] { "ali", "ayse", "can" });

        Assert.All(shares.Values, v => Assert.Equal(300m, v));
    }

    [Fact]
    public void SplitEqually_TekKisiTutarinTamaminiOder()
    {
        var shares = ExpenseCalculator.SplitEqually(57.5m, new[] { "ali" });

        Assert.Equal(57.5m, Assert.Single(shares).Value);
    }

    [Fact]
    public void SplitEqually_KimseYoksaBosDoner()
    {
        Assert.Empty(ExpenseCalculator.SplitEqually(100m, Array.Empty<string>()));
    }

    // Tutarlar metin olarak verilir: double -> decimal dönüşümü 0,01 gibi değerleri tam karşılayamaz
    [Theory]
    [InlineData("0.01", 3)]
    [InlineData("10", 3)]
    [InlineData("99.99", 7)]
    [InlineData("1234.56", 5)]
    [InlineData("1000000", 9)]
    public void SplitEqually_PaylarinToplamiTutaraEsittir(string amount, int people)
    {
        var total = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        var ids = Enumerable.Range(1, people).Select(i => $"kisi{i}").ToList();

        var shares = ExpenseCalculator.SplitEqually(total, ids);

        Assert.Equal(total, shares.Values.Sum());
        // Paylar arasında en fazla 1 kuruş fark olur
        Assert.True(shares.Values.Max() - shares.Values.Min() <= 0.01m);
    }

    // ---------- Settle ----------

    [Fact]
    public void Settle_IkiKisi_BorcluAlacakliyaOder()
    {
        var balances = new[] { Balance("ali", 450m), Balance("ayse", -450m) };

        var payment = Assert.Single(ExpenseCalculator.Settle(balances));

        Assert.Equal("ayse", payment.FromUserId);
        Assert.Equal("ali", payment.ToUserId);
        Assert.Equal(450m, payment.Amount);
    }

    [Fact]
    public void Settle_HerkesinHesabiKapaliysaOdemeYok()
    {
        var balances = new[] { Balance("ali", 0m), Balance("ayse", 0m) };

        Assert.Empty(ExpenseCalculator.Settle(balances));
    }

    [Fact]
    public void Settle_BirebirEslesmelerOncelikliOlur()
    {
        // Yalnızca "en çok borçlu en çok alacaklıya" kuralı 4 ödeme çıkarır;
        // önce birebir eşleşen tutarlar kapatılınca 3 ödeme yeter.
        var balances = new[]
        {
            Balance("ali", 4m), Balance("berk", 6m),
            Balance("can", -4m), Balance("deniz", -3m), Balance("ece", -3m)
        };

        var settlements = ExpenseCalculator.Settle(balances);

        Assert.Equal(3, settlements.Count);
        Assert.Contains(settlements, s => s.FromUserId == "can" && s.ToUserId == "ali" && s.Amount == 4m);
        Assert.All(Apply(balances, settlements).Values, v => Assert.Equal(0m, v));
    }

    [Fact]
    public void Settle_KurusHassasiyetindeCalisir()
    {
        var balances = new[] { Balance("ali", 0.01m), Balance("ayse", -0.01m) };

        Assert.Equal(0.01m, Assert.Single(ExpenseCalculator.Settle(balances)).Amount);
    }

    [Fact]
    public void Settle_AyniBakiyelerHepAyniSonucuVerir()
    {
        var balances = new[] { Balance("ali", 50m), Balance("berk", 50m), Balance("can", -100m) };

        var first = ExpenseCalculator.Settle(balances);
        var second = ExpenseCalculator.Settle(balances.Reverse());

        Assert.Equal(
            first.Select(s => (s.FromUserId, s.ToUserId, s.Amount)),
            second.Select(s => (s.FromUserId, s.ToUserId, s.Amount)));
    }

    [Fact]
    public void Settle_ToplamiSifirOlmayanBakiyelerdeHataVerir()
    {
        var balances = new[] { Balance("ali", 10m), Balance("ayse", -5m) };

        Assert.Throws<ArgumentException>(() => ExpenseCalculator.Settle(balances));
    }

    [Fact]
    public void Settle_RastgeleBakiyelerdeHerkesinHesabiKapanir()
    {
        var random = new Random(42); // aynı tohum: test her çalıştırmada aynı verilerle koşar
        for (var round = 0; round < 500; round++)
        {
            var count = random.Next(2, 9);
            var balances = Enumerable.Range(0, count - 1)
                .Select(i => Balance($"kisi{i}", random.Next(-50_000, 50_001) / 100m))
                .ToList();
            balances.Add(Balance($"kisi{count - 1}", -balances.Sum(b => b.Balance)));

            var settlements = ExpenseCalculator.Settle(balances);

            Assert.All(settlements, s => Assert.True(s.Amount > 0));
            Assert.All(Apply(balances, settlements).Values, v => Assert.Equal(0m, v));
            // n kişide en fazla n-1 ödeme
            var nonZero = balances.Count(b => b.Balance != 0);
            Assert.True(settlements.Count <= Math.Max(0, nonZero - 1));
        }
    }
}
