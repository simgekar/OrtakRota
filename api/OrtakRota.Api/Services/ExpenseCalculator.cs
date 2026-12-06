using OrtakRota.Api.Dtos;

namespace OrtakRota.Api.Services;

/// Harcama bölüşümü ve borç hesabı (veritabanından bağımsız, saf hesaplama)
public static class ExpenseCalculator
{
    /// Tutarı kişiler arasında kuruşuna kadar eşit böler.
    /// Bölünemeyen kuruşlar listenin başındaki kişilere birer birer eklenir (ör. 100 TL / 3 = 33,34 + 33,33 + 33,33).
    public static Dictionary<string, decimal> SplitEqually(decimal amount, IReadOnlyList<string> userIds)
    {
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

    /// Bakiyelerden (Paid - Owed) "kim kime ne kadar ödemeli" listesini çıkarır.
    /// En çok borçlu olan, en çok alacaklı olana öder; böylece ödeme sayısı en aza iner.
    public static List<SettlementDto> Settle(IEnumerable<MemberBalanceDto> balances)
    {
        var debtors = balances.Where(b => b.Balance < 0)
            .Select(b => (b.UserId, b.FullName, Amount: -b.Balance))
            .OrderByDescending(b => b.Amount).ToList();
        var creditors = balances.Where(b => b.Balance > 0)
            .Select(b => (b.UserId, b.FullName, Amount: b.Balance))
            .OrderByDescending(b => b.Amount).ToList();

        var settlements = new List<SettlementDto>();
        int d = 0, c = 0;
        while (d < debtors.Count && c < creditors.Count)
        {
            var pay = Math.Min(debtors[d].Amount, creditors[c].Amount);
            if (pay > 0)
            {
                settlements.Add(new SettlementDto
                {
                    FromUserId = debtors[d].UserId,
                    FromName = debtors[d].FullName,
                    ToUserId = creditors[c].UserId,
                    ToName = creditors[c].FullName,
                    Amount = pay
                });
            }

            debtors[d] = debtors[d] with { Amount = debtors[d].Amount - pay };
            creditors[c] = creditors[c] with { Amount = creditors[c].Amount - pay };
            if (debtors[d].Amount == 0) d++;
            if (creditors[c].Amount == 0) c++;
        }
        return settlements;
    }
}
