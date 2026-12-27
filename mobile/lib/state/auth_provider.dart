import 'package:flutter/foundation.dart';

import '../models/app_user.dart';
import '../services/auth_service.dart';

enum AuthStatus { unknown, authenticated, unauthenticated }

/// Oturum durumunu tutar; değiştiğinde dinleyen ekranlara ve router'a haber verir.
class AuthProvider extends ChangeNotifier {
  AuthProvider(this._authService);

  final AuthService _authService;

  AuthStatus status = AuthStatus.unknown;
  AppUser? user;

  /// Açılışta oturum geri yüklenirken sunucuya ulaşılamadıysa hata burada tutulur
  Object? startupError;

  bool get isLoggedIn => status == AuthStatus.authenticated;

  Future<void> init() async {
    startupError = null;
    status = AuthStatus.unknown;
    notifyListeners();
    try {
      user = await _authService.currentUser();
      status = user != null ? AuthStatus.authenticated : AuthStatus.unauthenticated;
    } catch (error) {
      // Kayıtlı oturum silinmez; açılış ekranı hatayı ve "Tekrar dene"yi gösterir
      startupError = error;
    }
    notifyListeners();
  }

  /// Açılış ekranındaki "Giriş ekranına git": kayıtlı oturumu kullanmadan devam eder
  Future<void> continueToLogin() async {
    await logout();
  }

  Future<void> login(String email, String password) async {
    user = await _authService.login(email, password);
    status = AuthStatus.authenticated;
    notifyListeners();
  }

  Future<void> register(String fullName, String email, String password) async {
    user = await _authService.register(fullName, email, password);
    status = AuthStatus.authenticated;
    notifyListeners();
  }

  /// Profilde ad değişince ekranlardaki kullanıcı adı da güncellensin
  void updateFullName(String fullName) {
    final current = user;
    if (current == null) return;
    user = AppUser(
      id: current.id,
      fullName: fullName,
      email: current.email,
      roles: current.roles,
    );
    notifyListeners();
  }

  Future<void> logout() async {
    await _authService.logout();
    user = null;
    status = AuthStatus.unauthenticated;
    notifyListeners();
  }
}
