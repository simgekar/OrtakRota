/// Giriş yapan kullanıcının profili (GET /api/profile)
class Profile {
  final String id;
  final String fullName;
  final String email;
  final List<String> roles;
  final DateTime createdAt;
  final int tripCount;
  final int ownedTripCount;
  final int placeCount;
  final int paidExpenseCount;
  final double totalPaid;

  const Profile({
    required this.id,
    required this.fullName,
    required this.email,
    required this.roles,
    required this.createdAt,
    required this.tripCount,
    required this.ownedTripCount,
    required this.placeCount,
    required this.paidExpenseCount,
    required this.totalPaid,
  });

  factory Profile.fromJson(Map<String, dynamic> json) {
    return Profile(
      id: json['id'] as String,
      fullName: json['fullName'] as String,
      email: json['email'] as String,
      roles: (json['roles'] as List<dynamic>? ?? []).map((r) => r as String).toList(),
      createdAt: DateTime.parse(json['createdAt'] as String),
      tripCount: json['tripCount'] as int,
      ownedTripCount: json['ownedTripCount'] as int,
      placeCount: json['placeCount'] as int,
      paidExpenseCount: json['paidExpenseCount'] as int,
      totalPaid: (json['totalPaid'] as num).toDouble(),
    );
  }

  bool get isAdmin => roles.contains('Admin');
}
