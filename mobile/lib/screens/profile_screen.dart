import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/profile.dart';
import '../services/profile_service.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';
import '../utils/responsive.dart';
import '../utils/validators.dart';
import '../widgets/state_views.dart';

final _money = NumberFormat.currency(locale: 'tr_TR', symbol: '₺', decimalDigits: 2);

/// Profil: kullanıcı bilgileri, uygulamadaki özet sayılar, ad güncelleme, şifre değiştirme, çıkış.
/// Telefonda tek sütun; tablet ve geniş ekranda bilgiler solda, formlar sağda.
class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  late Future<Profile> _future;

  @override
  void initState() {
    super.initState();
    _future = context.read<ProfileService>().getProfile();
  }

  Future<void> _reload() async {
    final future = context.read<ProfileService>().getProfile();
    setState(() => _future = future);
    try {
      await future;
    } catch (_) {}
  }

  Future<void> _editName(Profile profile) async {
    final service = context.read<ProfileService>();
    final auth = context.read<AuthProvider>();
    final messenger = ScaffoldMessenger.of(context);
    final controller = TextEditingController(text: profile.fullName);
    final formKey = GlobalKey<FormState>();

    final newName = await showDialog<String>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Adını düzenle'),
        content: Form(
          key: formKey,
          child: TextFormField(
            controller: controller,
            autofocus: true,
            textCapitalization: TextCapitalization.words,
            decoration: const InputDecoration(
              labelText: 'Ad soyad',
              prefixIcon: Icon(Icons.badge_outlined),
            ),
            validator: Validators.fullName,
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () {
              if (formKey.currentState!.validate()) {
                Navigator.of(dialogContext).pop(controller.text.trim());
              }
            },
            child: const Text('Kaydet'),
          ),
        ],
      ),
    );
    controller.dispose();
    if (newName == null || newName == profile.fullName) return;

    try {
      final updated = await service.updateName(newName);
      auth.updateFullName(updated.fullName);
      if (!mounted) return;
      setState(() => _future = Future.value(updated));
      messenger.showSnackBar(const SnackBar(content: Text('Adın güncellendi.')));
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    }
  }

  Future<void> _logout() async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Çıkış yap'),
        content: const Text('Oturumu kapatmak istiyor musun?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Çıkış yap'),
          ),
        ],
      ),
    );
    if (ok == true && mounted) {
      // Router oturum kapanınca giriş ekranına yönlendirir
      await context.read<AuthProvider>().logout();
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Profilim')),
      body: FutureBuilder<Profile>(
        future: _future,
        builder: (context, snapshot) {
          if (snapshot.connectionState == ConnectionState.waiting && !snapshot.hasData) {
            return const LoadingView(message: 'Profil yükleniyor...');
          }
          if (snapshot.hasError) {
            return ErrorView(error: snapshot.error!, onRetry: _reload);
          }
          final profile = snapshot.data!;

          final info = [
            _Header(profile: profile, onEditName: () => _editName(profile)),
            const SizedBox(height: 16),
            _Stats(profile: profile),
          ];
          final actions = [
            const _PasswordCard(),
            const SizedBox(height: 16),
            OutlinedButton.icon(
              onPressed: _logout,
              icon: const Icon(Icons.logout),
              label: const Text('Çıkış yap'),
              style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(48)),
            ),
          ];

          return RefreshIndicator(
            onRefresh: _reload,
            child: LayoutBuilder(
              builder: (context, constraints) {
                final wide = Responsive.sizeOf(constraints.maxWidth) != ScreenSize.compact;
                return SingleChildScrollView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  padding: const EdgeInsets.all(16),
                  child: Center(
                    child: ConstrainedBox(
                      constraints: BoxConstraints(maxWidth: wide ? 1000 : 560),
                      child: wide
                          ? Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(child: Column(children: info)),
                                const SizedBox(width: 24),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.stretch,
                                    children: actions,
                                  ),
                                ),
                              ],
                            )
                          : Column(
                              crossAxisAlignment: CrossAxisAlignment.stretch,
                              children: [...info, const SizedBox(height: 16), ...actions],
                            ),
                    ),
                  ),
                );
              },
            ),
          );
        },
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.profile, required this.onEditName});

  final Profile profile;
  final VoidCallback onEditName;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final initials = profile.fullName
        .split(' ')
        .where((part) => part.isNotEmpty)
        .take(2)
        .map((part) => part[0].toUpperCase())
        .join();

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          children: [
            CircleAvatar(
              radius: 40,
              backgroundColor: theme.colorScheme.primaryContainer,
              child: Text(initials.isEmpty ? '?' : initials,
                  style: theme.textTheme.headlineSmall
                      ?.copyWith(color: theme.colorScheme.onPrimaryContainer)),
            ),
            const SizedBox(height: 12),
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Flexible(
                  child: Text(profile.fullName,
                      style: theme.textTheme.titleLarge, textAlign: TextAlign.center),
                ),
                IconButton(
                  tooltip: 'Adını düzenle',
                  icon: const Icon(Icons.edit_outlined, size: 20),
                  onPressed: onEditName,
                ),
              ],
            ),
            Text(profile.email),
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              alignment: WrapAlignment.center,
              children: [
                Chip(
                  avatar: Icon(
                      profile.isAdmin
                          ? Icons.admin_panel_settings_outlined
                          : Icons.person_outline,
                      size: 18),
                  label: Text(profile.isAdmin ? 'Yönetici' : 'Kullanıcı'),
                ),
                Chip(
                  avatar: const Icon(Icons.event_outlined, size: 18),
                  label: Text(
                      'Üyelik: ${DateFormat('dd.MM.yyyy').format(profile.createdAt.toLocal())}'),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _Stats extends StatelessWidget {
  const _Stats({required this.profile});

  final Profile profile;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final items = [
      (Icons.luggage_outlined, '${profile.tripCount}', 'Gezi'),
      (Icons.flag_outlined, '${profile.ownedTripCount}', 'Kurduğum gezi'),
      (Icons.place_outlined, '${profile.placeCount}', 'Önerdiğim mekan'),
      (Icons.receipt_long_outlined, '${profile.paidExpenseCount}', 'Ödediğim harcama'),
    ];

    return Column(
      children: [
        GridView.count(
          crossAxisCount: 2,
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          childAspectRatio: 2.2,
          mainAxisSpacing: 8,
          crossAxisSpacing: 8,
          children: [
            for (final (icon, value, label) in items)
              Card(
                margin: EdgeInsets.zero,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 12),
                  child: Row(
                    children: [
                      Icon(icon, color: theme.colorScheme.primary),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(value, style: theme.textTheme.titleLarge),
                            Text(label,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: theme.textTheme.bodySmall),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ),
          ],
        ),
        const SizedBox(height: 8),
        Card(
          margin: EdgeInsets.zero,
          color: theme.colorScheme.secondaryContainer,
          child: ListTile(
            leading: const Icon(Icons.account_balance_wallet_outlined),
            title: const Text('Tüm gezilerde ödediğim toplam'),
            trailing: Text(_money.format(profile.totalPaid),
                style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold)),
          ),
        ),
      ],
    );
  }
}

/// Şifre değiştirme formu (mevcut şifre, yeni şifre, tekrar)
class _PasswordCard extends StatefulWidget {
  const _PasswordCard();

  @override
  State<_PasswordCard> createState() => _PasswordCardState();
}

class _PasswordCardState extends State<_PasswordCard> {
  final _formKey = GlobalKey<FormState>();
  final _current = TextEditingController();
  final _new = TextEditingController();
  final _confirm = TextEditingController();
  bool _obscure = true;
  bool _isSaving = false;

  @override
  void dispose() {
    _current.dispose();
    _new.dispose();
    _confirm.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate()) return;
    final service = context.read<ProfileService>();
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _isSaving = true);
    try {
      await service.changePassword(
        currentPassword: _current.text,
        newPassword: _new.text,
        confirmPassword: _confirm.text,
      );
      _current.clear();
      _new.clear();
      _confirm.clear();
      FocusManager.instance.primaryFocus?.unfocus();
      messenger.showSnackBar(const SnackBar(content: Text('Şifren değiştirildi.')));
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final toggle = IconButton(
      tooltip: _obscure ? 'Şifreyi göster' : 'Şifreyi gizle',
      icon: Icon(_obscure ? Icons.visibility_outlined : Icons.visibility_off_outlined),
      onPressed: () => setState(() => _obscure = !_obscure),
    );

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Form(
          key: _formKey,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text('Şifre değiştir', style: theme.textTheme.titleMedium),
              const SizedBox(height: 12),
              TextFormField(
                controller: _current,
                obscureText: _obscure,
                decoration: InputDecoration(
                  labelText: 'Mevcut şifre',
                  prefixIcon: const Icon(Icons.lock_outline),
                  suffixIcon: toggle,
                ),
                validator: Validators.loginPassword,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _new,
                obscureText: _obscure,
                decoration: const InputDecoration(
                  labelText: 'Yeni şifre',
                  helperText: 'En az 6 karakter, büyük harf, küçük harf ve rakam',
                  prefixIcon: Icon(Icons.key_outlined),
                ),
                validator: (value) {
                  final error = Validators.newPassword(value);
                  if (error != null) return error;
                  if (value == _current.text) return 'Yeni şifre mevcut şifreden farklı olmalı.';
                  return null;
                },
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _confirm,
                obscureText: _obscure,
                decoration: const InputDecoration(
                  labelText: 'Yeni şifre (tekrar)',
                  prefixIcon: Icon(Icons.key_outlined),
                ),
                validator: (value) =>
                    value != _new.text ? 'Yeni şifreler eşleşmiyor.' : null,
              ),
              const SizedBox(height: 16),
              FilledButton.icon(
                onPressed: _isSaving ? null : _save,
                icon: _isSaving
                    ? const SizedBox(
                        width: 18,
                        height: 18,
                        child: CircularProgressIndicator(strokeWidth: 2))
                    : const Icon(Icons.check),
                label: const Text('Şifreyi değiştir'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
