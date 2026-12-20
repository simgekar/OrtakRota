using OrtakRota.Web.Dtos;

namespace OrtakRota.Web.Services;

// Harcama bölüşümü ve borç hesabı (veritabanından bağımsız, saf hesaplama)
public static class ExpenseCalculator
{
    // Tutarı kişiler arasında kuruşuna kadar eşit böler.
    // Bölünemeyen kuruşlar listenin başındaki kişilere birer birer eklenir
    // (örn. 100 TL / 3 kişi = 33,34 + 33,33 + 33,33).
    public static Dictionary<string, decimal> SplitEqually(decimal amount, IReadOnlyList<string> userIds)
    {
        if (userIds.Count == 0)
            return new Dictionary<string, decimal>();

        var cents = (long)decimal.Round(amount * 100, 0);
        var baseCents = cents / userIds.Count;
        var remainder = cents % userIds.Count;

        var result = new Dictionary<string, decimal>();
        for (var i = 0; i < userIds.Count; i++)
        {
            var share = baseCents + (i < remainder ? 1 : 0);
            result[userIds[i]] = share / 100m;
        }
        return result;
    }

    // Bakiyelerden "kim kime ne kadar ödemeli" listesini çıkarır.
    // 1) Borcu bir alacaklının alacağına birebir eşit olan kişi doğrudan ona öder (tek ödemeyle iki kişi kapanır).
    // 2) Kalanlarda her adımda en çok borçlu olan, en çok alacaklı olana öder.
    //    Her ödeme en az bir kişinin hesabını sıfırladığı için n kişide en fazla n-1 ödeme yapılır.
    // Eşit tutarlarda isim sırasına bakılır; böylece aynı bakiyeler hep aynı sonucu verir.
    public static List<SettlementDto> Settle(IEnumerable<MemberBalanceDto> balances)
    {
        var list = balances.Where(b => b.Balance != 0).ToList();
        if (list.Sum(b => b.Balance) != 0)
            throw new ArgumentException("Bakiyelerin toplamı sıfır olmalıdır.", nameof(balances));

        var debtors = list.Where(b => b.Balance < 0)
            .Select(b => new Party(b.UserId, b.FullName, -b.Balance))
            .OrderByDescending(p => p.Amount).ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
        var creditors = list.Where(b => b.Balance > 0)
            .Select(b => new Party(b.UserId, b.FullName, b.Balance))
            .OrderByDescending(p => p.Amount).ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToList();

        var settlements = new List<SettlementDto>();

        // 1) Birebir eşleşmeler
        foreach (var debtor in debtors)
        {
            var match = creditors.FirstOrDefault(c => c.Amount > 0 && c.Amount == debtor.Amount);
            if (match is null)
                continue;
            settlements.Add(Pay(debtor, match, debtor.Amount));
        }

        // 2) Kalanlar: en büyük borçlu en büyük alacaklıya öder
        while (true)
        {
            var debtor = Largest(debtors);
            var creditor = Largest(creditors);
            if (debtor is null || creditor is null)
                break;
            settlements.Add(Pay(debtor, creditor, Math.Min(debtor.Amount, creditor.Amount)));
        }

        return settlements;
    }

    private sealed class Party(string userId, string name, decimal amount)
    {
        public string UserId { get; } = userId;
        public string Name { get; } = name;
        public decimal Amount { get; set; } = amount;
    }

    private static Party? Largest(List<Party> parties) =>
        parties.Where(p => p.Amount > 0)
            .OrderByDescending(p => p.Amount)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();

    private static SettlementDto Pay(Party from, Party to, decimal amount)
    {
        from.Amount -= amount;
        to.Amount -= amount;
        return new SettlementDto
        {
            FromUserId = from.UserId,
            FromName = from.Name,
            ToUserId = to.UserId,
            ToName = to.Name,
            Amount = amount
        };
    }
}
