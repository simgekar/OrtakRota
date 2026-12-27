import 'package:dio/dio.dart';

import '../models/app_user.dart';
import '../utils/api_error.dart';
import 'api_client.dart';
import 'token_storage.dart';

class AuthService {
  AuthService(this._client, this._storage);

  final ApiClient _client;
  final TokenStorage _storage;

  Future<AppUser> login(String email, String password) async {
    final response = await _client.dio.post<Map<String, dynamic>>(
      '/api/auth/login',
      data: {'email': email, 'password': password},
    );
    return _saveSession(response.data!);
  }

  Future<AppUser> register(String fullName, String email, String password) async {
    final response = await _client.dio.post<Map<String, dynamic>>(
      '/api/auth/register',
      data: {'fullName': fullName, 'email': email, 'password': password},
    );
    return _saveSession(response.data!);
  }

  /// Kayıtlı token varsa API'ye sorarak kullanıcı bilgilerini getirir.
  /// Token yoksa ya da geçersizse null döner.
  Future<AppUser?> currentUser() async {
    final token = await _storage.readToken();
    if (token == null) return null;

    try {
      final response = await _client.dio.get<Map<String, dynamic>>('/api/auth/me');
      return AppUser.fromJson(response.data!);
    } on DioException catch (error) {
      // Yalnızca token geçersizse (401) oturum silinir. Sunucuya ulaşılamıyorsa
      // token saklanır ve hata yukarı iletilir; açılış ekranı "Tekrar dene" sunar.
      if (error.response?.statusCode == 401) {
        await _storage.deleteToken();
        return null;
      }
      rethrow;
    }
  }

  Future<void> logout() => _storage.deleteToken();

  Future<AppUser> _saveSession(Map<String, dynamic> json) async {
    await _storage.saveToken(json['token'] as String);
    return AppUser.fromJson(json['user'] as Map<String, dynamic>);
  }

  /// API'den gelen hatayı kullanıcıya gösterilecek Türkçe mesaja çevirir.
  /// Giriş ekranında 401, "e-posta veya şifre hatalı" anlamına gelir.
  static String errorMessage(Object error) {
    if (error is DioException && error.response?.statusCode == 401) {
      final data = error.response?.data;
      if (data is Map && data['message'] is String) return data['message'] as String;
      return 'E-posta veya şifre hatalı.';
    }
    return ApiError.from(error).message;
  }
}
