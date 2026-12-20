import 'package:flutter/material.dart';

import '../utils/api_error.dart';

/// Ekranlarda ortak kullanılan "yükleniyor", "hata" ve "boş liste" görünümleri.
/// Böylece her ekran aynı biçimde ve aynı dille durum bildirir.

class LoadingView extends StatelessWidget {
  const LoadingView({super.key, this.message = 'Yükleniyor...'});

  final String message;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const CircularProgressIndicator(),
          const SizedBox(height: 16),
          Text(message, style: Theme.of(context).textTheme.bodyMedium),
        ],
      ),
    );
  }
}

/// Hata türüne göre simge, başlık ve açıklama gösterir; "Tekrar dene" düğmesi sunar.
class ErrorView extends StatelessWidget {
  const ErrorView({super.key, required this.error, this.onRetry});

  final Object error;
  final VoidCallback? onRetry;

  static IconData _iconOf(ApiErrorKind kind) => switch (kind) {
        ApiErrorKind.offline => Icons.wifi_off_rounded,
        ApiErrorKind.timeout => Icons.hourglass_bottom_rounded,
        ApiErrorKind.unauthorized => Icons.lock_outline,
        ApiErrorKind.forbidden => Icons.block,
        ApiErrorKind.notFound => Icons.search_off_rounded,
        ApiErrorKind.validation => Icons.error_outline,
        ApiErrorKind.server => Icons.cloud_off_outlined,
        ApiErrorKind.unknown => Icons.error_outline,
      };

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final info = ApiError.from(error);

    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 420),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              CircleAvatar(
                radius: 36,
                backgroundColor: theme.colorScheme.errorContainer,
                child: Icon(_iconOf(info.kind), size: 36, color: theme.colorScheme.onErrorContainer),
              ),
              const SizedBox(height: 16),
              Text(info.title, style: theme.textTheme.titleMedium, textAlign: TextAlign.center),
              const SizedBox(height: 8),
              Text(info.message, textAlign: TextAlign.center),
              if (onRetry != null) ...[
                const SizedBox(height: 20),
                FilledButton.tonalIcon(
                  onPressed: onRetry,
                  icon: const Icon(Icons.refresh),
                  label: const Text('Tekrar dene'),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class EmptyView extends StatelessWidget {
  const EmptyView({
    super.key,
    required this.icon,
    required this.title,
    this.message,
    this.action,
  });

  final IconData icon;
  final String title;
  final String? message;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 64, color: theme.colorScheme.outline),
            const SizedBox(height: 12),
            Text(title, style: theme.textTheme.titleMedium, textAlign: TextAlign.center),
            if (message != null) ...[
              const SizedBox(height: 4),
              Text(message!, textAlign: TextAlign.center),
            ],
            if (action != null) ...[
              const SizedBox(height: 16),
              action!,
            ],
          ],
        ),
      ),
    );
  }
}
