/// Yönetim paneli özet sayıları (GET /api/admin/stats)
class AdminStats {
  final int userCount;
  final int adminCount;
  final int lockedUserCount;
  final int tripCount;
  final int placeCount;
  final int expenseCount;
  final double totalExpenseAmount;
  final int checklistItemCount;

  const AdminStats({
    required this.userCount,
    required this.adminCount,
    required this.lockedUserCount,
    required this.tripCount,
    required this.placeCount,
    required this.expenseCount,
    required this.totalExpenseAmount,
    required this.checklistItemCount,
  });

  factory AdminStats.fromJson(Map<String, dynamic> json) {
    return AdminStats(
      userCount: json['userCount'] as int,
      adminCount: json['adminCount'] as int,
      lockedUserCount: json['lockedUserCount'] as int,
      tripCount: json['tripCount'] as int,
      placeCount: json['placeCount'] as int,
      expenseCount: json['expenseCount'] as int,
      totalExpenseAmount: (json['totalExpenseAmount'] as num).toDouble(),
      checklistItemCount: json['checklistItemCount'] as int,
    );
  }
}

/// Site rolü ve o roldeki kullanıcı sayısı (GET /api/admin/roles)
class AdminRole {
  final String name;
  final int userCount;

  const AdminRole({required this.name, required this.userCount});

  factory AdminRole.fromJson(Map<String, dynamic> json) {
    return AdminRole(name: json['name'] as String, userCount: json['userCount'] as int);
  }
}

/// Yönetim panelindeki kullanıcı (GET /api/users)
class AdminUser {
  final String id;
  final String fullName;
  final String email;
  final List<String> roles;
  final bool isLocked;
  final int tripCount;
  final DateTime createdAt;

  /// Yalnızca detay isteğinde (GET /api/users/{id}) dolu gelir
  final List<AdminUserTrip> trips;

  const AdminUser({
    required this.id,
    required this.fullName,
    required this.email,
    required this.roles,
    required this.isLocked,
    required this.tripCount,
    required this.createdAt,
    this.trips = const [],
  });

  factory AdminUser.fromJson(Map<String, dynamic> json) {
    return AdminUser(
      id: json['id'] as String,
      fullName: json['fullName'] as String,
      email: json['email'] as String? ?? '',
      roles: (json['roles'] as List<dynamic>? ?? []).map((r) => r as String).toList(),
      isLocked: json['isLocked'] as bool? ?? false,
      tripCount: json['tripCount'] as int? ?? 0,
      createdAt: DateTime.parse(json['createdAt'] as String),
      trips: (json['trips'] as List<dynamic>? ?? [])
          .map((t) => AdminUserTrip.fromJson(t as Map<String, dynamic>))
          .toList(),
    );
  }

  bool get isAdmin => roles.contains('Admin');
}

class AdminUserTrip {
  final int tripId;
  final String name;
  final String role;
  final DateTime startDate;
  final DateTime endDate;

  const AdminUserTrip({
    required this.tripId,
    required this.name,
    required this.role,
    required this.startDate,
    required this.endDate,
  });

  factory AdminUserTrip.fromJson(Map<String, dynamic> json) {
    return AdminUserTrip(
      tripId: json['tripId'] as int,
      name: json['name'] as String,
      role: json['role'] as String,
      startDate: DateTime.parse(json['startDate'] as String),
      endDate: DateTime.parse(json['endDate'] as String),
    );
  }
}

/// Yönetim panelindeki gezi (GET /api/admin/trips)
class AdminTrip {
  final int id;
  final String name;
  final String ownerName;
  final String ownerEmail;
  final DateTime startDate;
  final DateTime endDate;
  final int memberCount;
  final int placeCount;
  final int expenseCount;
  final double totalExpenseAmount;

  const AdminTrip({
    required this.id,
    required this.name,
    required this.ownerName,
    required this.ownerEmail,
    required this.startDate,
    required this.endDate,
    required this.memberCount,
    required this.placeCount,
    required this.expenseCount,
    required this.totalExpenseAmount,
  });

  factory AdminTrip.fromJson(Map<String, dynamic> json) {
    return AdminTrip(
      id: json['id'] as int,
      name: json['name'] as String,
      ownerName: json['ownerName'] as String,
      ownerEmail: json['ownerEmail'] as String? ?? '',
      startDate: DateTime.parse(json['startDate'] as String),
      endDate: DateTime.parse(json['endDate'] as String),
      memberCount: json['memberCount'] as int,
      placeCount: json['placeCount'] as int,
      expenseCount: json['expenseCount'] as int,
      totalExpenseAmount: (json['totalExpenseAmount'] as num).toDouble(),
    );
  }
}
