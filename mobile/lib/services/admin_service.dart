import 'package:dio/dio.dart';

import '../models/admin.dart';

/// Yalnızca Admin rolüne açık yönetim uç noktaları
class AdminService {
  /// Dio, ApiClient'tan gelir; böylece token her isteğe otomatik eklenir.
  AdminService(this._dio);

  final Dio _dio;

  Future<AdminStats> getStats() async {
    final response = await _dio.get<Map<String, dynamic>>('/api/admin/stats');
    return AdminStats.fromJson(response.data!);
  }

  Future<List<AdminRole>> getRoles() async {
    final response = await _dio.get<List<dynamic>>('/api/admin/roles');
    return response.data!.map((j) => AdminRole.fromJson(j as Map<String, dynamic>)).toList();
  }

  /// search verilirse ad veya e-postada arar
  Future<List<AdminUser>> getUsers({String? search}) async {
    final response = await _dio.get<List<dynamic>>(
      '/api/users',
      queryParameters: (search == null || search.isEmpty) ? null : {'search': search},
    );
    return response.data!.map((j) => AdminUser.fromJson(j as Map<String, dynamic>)).toList();
  }

  Future<AdminUser> getUser(String id) async {
    final response = await _dio.get<Map<String, dynamic>>('/api/users/$id');
    return AdminUser.fromJson(response.data!);
  }

  /// role: "Admin" ya da "User"
  Future<void> updateRole(String id, String role) async {
    await _dio.put<void>('/api/users/$id/role', data: {'role': role});
  }

  Future<void> setLocked(String id, bool isLocked) async {
    await _dio.put<void>('/api/users/$id/lock', data: {'isLocked': isLocked});
  }

  Future<List<AdminTrip>> getTrips({String? search}) async {
    final response = await _dio.get<List<dynamic>>(
      '/api/admin/trips',
      queryParameters: (search == null || search.isEmpty) ? null : {'search': search},
    );
    return response.data!.map((j) => AdminTrip.fromJson(j as Map<String, dynamic>)).toList();
  }

  Future<void> deleteTrip(int id) async {
    await _dio.delete<void>('/api/admin/trips/$id');
  }
}
