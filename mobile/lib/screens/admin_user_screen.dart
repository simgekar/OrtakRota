import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/admin.dart';
import '../models/trip.dart' show roleLabelOf;
import '../services/admin_service.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';

/// Yönetim paneli: kullanıcı detayı, site rolü değiştirme ve hesabı askıya alma
class AdminUserScreen extends StatefulWidget {
  const AdminUserScreen({super.key, required this.userId});

  final String userId;

  @override
  State<AdminUserScreen> createState() => _AdminUserScreenState();
}

class _AdminUserScreenState extends State<AdminUserScreen> {
  late Future<AdminUser> _future;
  bool _isSaving = false;

  /// Geri dönünce listenin yenilenmesi için
  bool _changed = false;

  @override
  void initState() {
    super.initState();
    _future = context.read<AdminService>().getUser(widget.userId);
  }

  void _reload() {
    setState(() => _future = context.read<AdminService>().getUser(widget.userId));
  }

  Future<bool> _confirm(String title, String message, String action) async {
    final result = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(title),
        content: Text(message),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: Text(action),
          ),
        ],
      ),
    );
    return result ?? false;
  }

  Future<void> _run(Future<void> Function() action, String successMessage) async {
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _isSaving = true);
    try {
      await action();
      _changed = true;
      messenger.showSnackBar(SnackBar(content: Text(successMessage)));
      if (mounted) _reload();
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  Future<void> _setRole(AdminUser user, String role) async {
    if (user.roles.length == 1 && user.roles.first == role) return;
    final service = context.read<AdminService>();
    final ok = role == 'Admin'
        ? await _confirm('Yönetici yap',
            '${user.fullName} tüm gezileri ve kullanıcıları yönetebilecek. Emin misin?', 'Yönetici yap')
        : await _confirm('Yöneticiliği kaldır',
            '${user.fullName} normal kullanıcı olacak.', 'Kaldır');
    if (!ok) return;
    await _run(
      () => service.updateRole(user.id, role),
      role == 'Admin'
          ? '${user.fullName} artık yönetici. Değişiklik bir sonraki girişte geçerli olur.'
          : '${user.fullName} artık kullanıcı. Değişiklik bir sonraki girişte geçerli olur.',
    );
  }

  Future<void> _setLocked(AdminUser user, bool locked) async {
    final service = context.read<AdminService>();
    if (locked) {
      final ok = await _confirm(
        'Hesabı askıya al',
        '${user.fullName} giriş yapamayacak ve açık oturumu hemen kapanacak.',
        'Askıya al',
      );
      if (!ok) return;
    }
    await _run(
      () => service.setLocked(user.id, locked),
      locked ? '${user.fullName} askıya alındı.' : '${user.fullName} hesabı yeniden açıldı.',
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final myId = context.watch<AuthProvider>().user?.id;
    final dateFormat = DateFormat('dd.MM.yyyy');

    return PopScope(
      canPop: false,
      // Sistem geri tuşunda da değişiklik bilgisi listeye iletilir
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) context.pop(_changed);
      },
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Kullanıcı'),
          leading: BackButton(onPressed: () => context.pop(_changed)),
        ),
        body: FutureBuilder<AdminUser>(
          future: _future,
          builder: (context, snapshot) {
            if (snapshot.connectionState == ConnectionState.waiting && !snapshot.hasData) {
              return const Center(child: CircularProgressIndicator());
            }
            if (snapshot.hasError) {
              return Center(
                child: Padding(
                  padding: const EdgeInsets.all(24),
                  child: Text(TripService.errorMessage(snapshot.error!),
                      textAlign: TextAlign.center),
                ),
              );
            }
            final user = snapshot.data!;
            final isMe = user.id == myId;

            return Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 700),
                child: ListView(
                  padding: const EdgeInsets.all(16),
                  children: [
                    Row(
                      children: [
                        CircleAvatar(
                          radius: 28,
                          child: Text(
                            user.fullName.isNotEmpty ? user.fullName[0].toUpperCase() : '?',
                            style: theme.textTheme.titleLarge,
                          ),
                        ),
                        const SizedBox(width: 16),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(isMe ? '${user.fullName} (sen)' : user.fullName,
                                  style: theme.textTheme.titleLarge),
                              Text(user.email),
                              Text('Kayıt: ${dateFormat.format(user.createdAt.toLocal())}',
                                  style: theme.textTheme.bodySmall),
                            ],
                          ),
                        ),
                      ],
                    ),
                    if (user.isLocked) ...[
                      const SizedBox(height: 12),
                      Card(
                        color: theme.colorScheme.errorContainer,
                        child: const ListTile(
                          leading: Icon(Icons.block),
                          title: Text('Bu hesap askıya alınmış'),
                          subtitle: Text('Kullanıcı giriş yapamıyor.'),
                        ),
                      ),
                    ],
                    const SizedBox(height: 24),
                    Text('Site rolü', style: theme.textTheme.titleMedium),
                    const SizedBox(height: 8),
                    SegmentedButton<String>(
                      segments: const [
                        ButtonSegment(
                            value: 'User',
                            icon: Icon(Icons.person_outline),
                            label: Text('Kullanıcı')),
                        ButtonSegment(
                            value: 'Admin',
                            icon: Icon(Icons.admin_panel_settings_outlined),
                            label: Text('Yönetici')),
                      ],
                      selected: {user.isAdmin ? 'Admin' : 'User'},
                      onSelectionChanged: _isSaving || isMe
                          ? null
                          : (selection) => _setRole(user, selection.first),
                    ),
                    if (isMe)
                      Padding(
                        padding: const EdgeInsets.only(top: 4),
                        child: Text('Kendi rolünü değiştiremezsin.',
                            style: theme.textTheme.bodySmall),
                      ),
                    const SizedBox(height: 16),
                    Card(
                      child: SwitchListTile(
                        secondary: const Icon(Icons.block),
                        title: const Text('Hesabı askıya al'),
                        subtitle: Text(isMe
                            ? 'Kendi hesabını askıya alamazsın.'
                            : 'Askıdaki kullanıcı giriş yapamaz.'),
                        value: user.isLocked,
                        onChanged:
                            _isSaving || isMe ? null : (value) => _setLocked(user, value),
                      ),
                    ),
                    const SizedBox(height: 24),
                    Text('Üyesi olduğu geziler (${user.trips.length})',
                        style: theme.textTheme.titleMedium),
                    const SizedBox(height: 8),
                    if (user.trips.isEmpty)
                      const Text('Hiçbir geziye üye değil.')
                    else
                      Card(
                        child: Column(
                          children: [
                            for (final trip in user.trips)
                              ListTile(
                                leading: const Icon(Icons.luggage_outlined),
                                title: Text(trip.name),
                                subtitle: Text('${dateFormat.format(trip.startDate)} – '
                                    '${dateFormat.format(trip.endDate)}'),
                                trailing: Text(roleLabelOf(trip.role)),
                                onTap: () => context.push('/trips/${trip.tripId}'),
                              ),
                          ],
                        ),
                      ),
                  ],
                ),
              ),
            );
          },
        ),
      ),
    );
  }
}
