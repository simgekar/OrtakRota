import 'package:dio/dio.dart';

import '../models/profile.dart';

class ProfileService {
  /// Dio, ApiClient'tan gelir; böylece token her isteğe otomatik eklenir.
  ProfileService(this._dio);

  final Dio _dio;

  Future<Profile> getProfile() async {
    final response = await _dio.get<Map<String, dynamic>>('/api/profile');
    return Profile.fromJson(response.data!);
  }

  Future<Profile> updateName(String fullName) async {
    final response =
        await _dio.put<Map<String, dynamic>>('/api/profile', data: {'fullName': fullName});
    return Profile.fromJson(response.data!);
  }

  Future<void> changePassword({
    required String currentPassword,
    required String newPassword,
    required String confirmPassword,
  }) async {
    await _dio.put<void>('/api/profile/password', data: {
      'currentPassword': currentPassword,
      'newPassword': newPassword,
      'confirmPassword': confirmPassword,
    });
  }
}
