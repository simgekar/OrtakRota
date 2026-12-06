/// Bir gezideki ortak harcama (GET /api/trips/{id}/expenses)
class Expense {
  final int id;
  final int tripId;
  final String description;
  final double amount;
  final DateTime date;
  final String paidById;
  final String paidByName;
  final List<ExpenseShare> shares;

  /// Giriş yapan kullanıcı bu harcamayı düzenleyip silebilir mi?
  /// (Kurucu her harcamayı, Düzenleyici yalnızca kendi ödediğini)
  final bool canEdit;

  const Expense({
    required this.id,
    required this.tripId,
    required this.description,
    required this.amount,
    required this.date,
    required this.paidById,
    required this.paidByName,
    required this.shares,
    required this.canEdit,
  });

  factory Expense.fromJson(Map<String, dynamic> json) {
    return Expense(
      id: json['id'] as int,
      tripId: json['tripId'] as int,
      description: json['description'] as String,
      amount: (json['amount'] as num).toDouble(),
      date: DateTime.parse(json['date'] as String),
      paidById: json['paidById'] as String,
      paidByName: json['paidByName'] as String,
      shares: (json['shares'] as List<dynamic>? ?? [])
          .map((s) => ExpenseShare.fromJson(s as Map<String, dynamic>))
          .toList(),
      canEdit: json['canEdit'] as bool? ?? false,
    );
  }

  /// Tüm paylar eşit mi? (Formda bölüşüm türünü belirlemek için)
  bool get isEqualSplit {
    if (shares.isEmpty) return true;
    final first = shares.first.shareAmount;
    // Kuruş farkı (100 / 3 = 33,34 + 33,33 + 33,33) eşit sayılır
    return shares.every((s) => (s.shareAmount - first).abs() <= 0.011);
  }
}

class ExpenseShare {
  final String userId;
  final String fullName;
  final double shareAmount;

  const ExpenseShare({required this.userId, required this.fullName, required this.shareAmount});

  factory ExpenseShare.fromJson(Map<String, dynamic> json) {
    return ExpenseShare(
      userId: json['userId'] as String,
      fullName: json['fullName'] as String,
      shareAmount: (json['shareAmount'] as num).toDouble(),
    );
  }
}

/// Harcama ekleme/güncelleme formundan API'ye gönderilen veri.
/// shares verilirse kişi kişi tutarlar, verilmezse participantIds arasında eşit bölüşüm yapılır.
class ExpenseInput {
  final String description;
  final double amount;
  final DateTime date;
  final String paidById;
  final List<String>? participantIds;
  final Map<String, double>? shares;

  const ExpenseInput({
    required this.description,
    required this.amount,
    required this.date,
    required this.paidById,
    this.participantIds,
    this.shares,
  });

  Map<String, dynamic> toJson() => {
        'description': description,
        'amount': amount,
        'date': '${date.year.toString().padLeft(4, '0')}-'
            '${date.month.toString().padLeft(2, '0')}-'
            '${date.day.toString().padLeft(2, '0')}',
        'paidById': paidById,
        if (participantIds != null) 'participantIds': participantIds,
        if (shares != null)
          'shares': [
            for (final entry in shares!.entries) {'userId': entry.key, 'amount': entry.value},
          ],
      };
}

/// Borç özeti (GET /api/trips/{id}/expenses/summary)
class ExpenseSummary {
  final int tripId;
  final double totalAmount;
  final int expenseCount;
  final List<MemberBalance> members;
  final List<Settlement> settlements;

  const ExpenseSummary({
    required this.tripId,
    required this.totalAmount,
    required this.expenseCount,
    required this.members,
    required this.settlements,
  });

  factory ExpenseSummary.fromJson(Map<String, dynamic> json) {
    return ExpenseSummary(
      tripId: json['tripId'] as int,
      totalAmount: (json['totalAmount'] as num).toDouble(),
      expenseCount: json['expenseCount'] as int,
      members: (json['members'] as List<dynamic>)
          .map((m) => MemberBalance.fromJson(m as Map<String, dynamic>))
          .toList(),
      settlements: (json['settlements'] as List<dynamic>)
          .map((s) => Settlement.fromJson(s as Map<String, dynamic>))
          .toList(),
    );
  }
}

/// Bir üyenin ödediği, payına düşen ve aradaki fark (artı: alacaklı, eksi: borçlu)
class MemberBalance {
  final String userId;
  final String fullName;
  final double paid;
  final double owed;
  final double balance;

  const MemberBalance({
    required this.userId,
    required this.fullName,
    required this.paid,
    required this.owed,
    required this.balance,
  });

  factory MemberBalance.fromJson(Map<String, dynamic> json) {
    return MemberBalance(
      userId: json['userId'] as String,
      fullName: json['fullName'] as String,
      paid: (json['paid'] as num).toDouble(),
      owed: (json['owed'] as num).toDouble(),
      balance: (json['balance'] as num).toDouble(),
    );
  }
}

/// Hesaplaşma adımı: fromName, toName'e amount kadar öder
class Settlement {
  final String fromUserId;
  final String fromName;
  final String toUserId;
  final String toName;
  final double amount;

  const Settlement({
    required this.fromUserId,
    required this.fromName,
    required this.toUserId,
    required this.toName,
    required this.amount,
  });

  factory Settlement.fromJson(Map<String, dynamic> json) {
    return Settlement(
      fromUserId: json['fromUserId'] as String,
      fromName: json['fromName'] as String,
      toUserId: json['toUserId'] as String,
      toName: json['toName'] as String,
      amount: (json['amount'] as num).toDouble(),
    );
  }
}
