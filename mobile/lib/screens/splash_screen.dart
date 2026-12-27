import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../state/auth_provider.dart';
import '../widgets/state_views.dart';

/// Açılış ekranı: kayıtlı oturum geri yüklenirken bekler.
/// Sunucuya ulaşılamazsa oturumu silmeden hata ve "Tekrar dene" gösterir.
class SplashScreen extends StatelessWidget {
  const SplashScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();
    final error = auth.startupError;

    return Scaffold(
      body: SafeArea(
        child: error == null
            ? const LoadingView(message: 'OrtakRota açılıyor...')
            : Column(
                children: [
                  Expanded(child: ErrorView(error: error, onRetry: auth.init)),
                  Padding(
                    padding: const EdgeInsets.only(bottom: 24),
                    child: TextButton(
                      onPressed: auth.continueToLogin,
                      child: const Text('Giriş ekranına git'),
                    ),
                  ),
                ],
              ),
      ),
    );
  }
}
