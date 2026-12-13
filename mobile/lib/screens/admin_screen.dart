import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/admin.dart';
import '../services/admin_service.dart';
import '../services/trip_service.dart';

final _money = NumberFormat.currency(locale: 'tr_TR', symbol: '₺', decimalDigits: 2);
final _date = DateFormat('dd.MM.yyyy');

/// Yönetim paneli (yalnızca Admin): özet, kullanıcılar ve tüm geziler
class AdminScreen extends StatelessWidget {
  const AdminScreen({super.key});

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 3,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Yönetim Paneli'),
          bottom: const TabBar(
            tabs: [
              Tab(icon: Icon(Icons.dashboard_outlined), text: 'Özet'),
              Tab(icon: Icon(Icons.people_outline), text: 'Kullanıcılar'),
              Tab(icon: Icon(Icons.luggage_outlined), text: 'Geziler'),
            ],
          ),
        ),
        body: const TabBarView(
          children: [_StatsTab(), _UsersTab(), _TripsTab()],
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- Özet

class _StatsTab extends StatefulWidget {
  const _StatsTab();

  @override
  State<_StatsTab> createState() => _StatsTabState();
}

class _StatsTabState extends State<_StatsTab> with AutomaticKeepAliveClientMixin {
  late Future<(AdminStats, List<AdminRole>)> _future;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _future = _load();
  }

  Future<(AdminStats, List<AdminRole>)> _load() async {
    final service = context.read<AdminService>();
    final results = await Future.wait([service.getStats(), service.getRoles()]);
    return (results[0] as AdminStats, results[1] as List<AdminRole>);
  }

  Future<void> _refresh() async {
    final future = _load();
    setState(() => _future = future);
    try {
      await future;
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final theme = Theme.of(context);

    return FutureBuilder<(AdminStats, List<AdminRole>)>(
      future: _future,
      builder: (context, snapshot) {
        if (snapshot.connectionState == ConnectionState.waiting && !snapshot.hasData) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snapshot.hasError) {
          return _ErrorView(error: snapshot.error!, onRetry: _refresh);
        }
        final (stats, roles) = snapshot.data!;
        final tiles = [
          (Icons.people_outline, 'Kullanıcı', '${stats.userCount}'),
          (Icons.admin_panel_settings_outlined, 'Yönetici', '${stats.adminCount}'),
          (Icons.block, 'Askıdaki hesap', '${stats.lockedUserCount}'),
          (Icons.luggage_outlined, 'Gezi', '${stats.tripCount}'),
          (Icons.place_outlined, 'Mekan', '${stats.placeCount}'),
          (Icons.receipt_long_outlined, 'Harcama', '${stats.expenseCount}'),
          (Icons.checklist, 'Liste maddesi', '${stats.checklistItemCount}'),
        ];

        return RefreshIndicator(
          onRefresh: _refresh,
          child: ListView(
            padding: const EdgeInsets.all(16),
            children: [
              Card(
                color: theme.colorScheme.primaryContainer,
                child: ListTile(
                  leading: const Icon(Icons.account_balance_wallet_outlined),
                  title: const Text('Tüm gezilerdeki toplam harcama'),
                  trailing: Text(_money.format(stats.totalExpenseAmount),
                      style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.bold)),
                ),
              ),
              const SizedBox(height: 8),
              // Telefonda 2, geniş ekranda 3-4 sütun
              LayoutBuilder(
                builder: (context, constraints) {
                  final columns = constraints.maxWidth > 700
                      ? 4
                      : constraints.maxWidth > 450
                          ? 3
                          : 2;
                  return GridView.count(
                    crossAxisCount: columns,
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    childAspectRatio: 1.6,
                    mainAxisSpacing: 8,
                    crossAxisSpacing: 8,
                    children: [
                      for (final (icon, label, value) in tiles)
                        Card(
                          child: Padding(
                            padding: const EdgeInsets.all(12),
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                Icon(icon),
                                const SizedBox(height: 4),
                                Text(value, style: theme.textTheme.titleLarge),
                                Text(label, textAlign: TextAlign.center),
                              ],
                            ),
                          ),
                        ),
                    ],
                  );
                },
              ),
              const SizedBox(height: 16),
              Text('Roller', style: theme.textTheme.titleMedium),
              const SizedBox(height: 8),
              Card(
                child: Column(
                  children: [
                    for (final role in roles)
                      ListTile(
                        leading: Icon(role.name == 'Admin'
                            ? Icons.admin_panel_settings_outlined
                            : Icons.person_outline),
                        title: Text(role.name == 'Admin' ? 'Yönetici (Admin)' : 'Kullanıcı (User)'),
                        trailing: Text('${role.userCount} kişi'),
                      ),
                  ],
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}

// ---------------------------------------------------------------- Kullanıcılar

class _UsersTab extends StatefulWidget {
  const _UsersTab();

  @override
  State<_UsersTab> createState() => _UsersTabState();
}

class _UsersTabState extends State<_UsersTab> with AutomaticKeepAliveClientMixin {
  final _searchController = TextEditingController();
  Timer? _debounce;
  late Future<List<AdminUser>> _future;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _future = context.read<AdminService>().getUsers();
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    final future = context.read<AdminService>().getUsers(search: _searchController.text.trim());
    setState(() => _future = future);
    try {
      await future;
    } catch (_) {}
  }

  /// Yazmayı bıraktıktan kısa süre sonra arar (her harfte istek gitmesin)
  void _onSearchChanged(String _) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 400), _refresh);
  }

  Future<void> _open(AdminUser user) async {
    final changed = await context.push<bool>('/admin/users/${user.id}');
    if (changed == true && mounted) _refresh();
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final theme = Theme.of(context);

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
          child: TextField(
            controller: _searchController,
            decoration: const InputDecoration(
              hintText: 'Ad veya e-posta ile ara',
              prefixIcon: Icon(Icons.search),
              isDense: true,
            ),
            onChanged: _onSearchChanged,
          ),
        ),
        Expanded(
          child: FutureBuilder<List<AdminUser>>(
            future: _future,
            builder: (context, snapshot) {
              if (snapshot.connectionState == ConnectionState.waiting && !snapshot.hasData) {
                return const Center(child: CircularProgressIndicator());
              }
              if (snapshot.hasError) {
                return _ErrorView(error: snapshot.error!, onRetry: _refresh);
              }
              final users = snapshot.data!;
              return RefreshIndicator(
                onRefresh: _refresh,
                child: users.isEmpty
                    ? ListView(children: const [
                        SizedBox(height: 80),
                        Text('Kullanıcı bulunamadı.', textAlign: TextAlign.center),
                      ])
                    : ListView.separated(
                        padding: const EdgeInsets.only(bottom: 24),
                        itemCount: users.length,
                        separatorBuilder: (context, index) => const Divider(height: 1),
                        itemBuilder: (context, index) {
                          final user = users[index];
                          return ListTile(
                            leading: CircleAvatar(
                              backgroundColor: user.isLocked
                                  ? theme.colorScheme.errorContainer
                                  : null,
                              child: Icon(user.isLocked
                                  ? Icons.block
                                  : user.isAdmin
                                      ? Icons.admin_panel_settings_outlined
                                      : Icons.person_outline),
                            ),
                            title: Text(user.fullName),
                            subtitle: Text('${user.email}\n${user.tripCount} gezi'),
                            isThreeLine: true,
                            trailing: Wrap(
                              spacing: 4,
                              children: [
                                if (user.isAdmin) const _Badge(text: 'Yönetici'),
                                if (user.isLocked) const _Badge(text: 'Askıda', error: true),
                              ],
                            ),
                            onTap: () => _open(user),
                          );
                        },
                      ),
              );
            },
          ),
        ),
      ],
    );
  }
}

// ---------------------------------------------------------------- Geziler

class _TripsTab extends StatefulWidget {
  const _TripsTab();

  @override
  State<_TripsTab> createState() => _TripsTabState();
}

class _TripsTabState extends State<_TripsTab> with AutomaticKeepAliveClientMixin {
  final _searchController = TextEditingController();
  Timer? _debounce;
  late Future<List<AdminTrip>> _future;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _future = context.read<AdminService>().getTrips();
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    final future = context.read<AdminService>().getTrips(search: _searchController.text.trim());
    setState(() => _future = future);
    try {
      await future;
    } catch (_) {}
  }

  void _onSearchChanged(String _) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 400), _refresh);
  }

  Future<void> _delete(AdminTrip trip) async {
    final service = context.read<AdminService>();
    final messenger = ScaffoldMessenger.of(context);
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Geziyi sil'),
        content: Text(
            '"${trip.name}" (kurucu: ${trip.ownerName}) içindeki tüm mekan, plan, harcama ve '
            'liste maddeleriyle birlikte silinecek. Bu işlem geri alınamaz.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            style: FilledButton.styleFrom(
              backgroundColor: Theme.of(dialogContext).colorScheme.error,
              foregroundColor: Theme.of(dialogContext).colorScheme.onError,
            ),
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Sil'),
          ),
        ],
      ),
    );
    if (ok != true) return;
    try {
      await service.deleteTrip(trip.id);
      messenger.showSnackBar(SnackBar(content: Text('"${trip.name}" silindi.')));
      if (mounted) _refresh();
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    }
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
          child: TextField(
            controller: _searchController,
            decoration: const InputDecoration(
              hintText: 'Gezi adı veya kurucu ile ara',
              prefixIcon: Icon(Icons.search),
              isDense: true,
            ),
            onChanged: _onSearchChanged,
          ),
        ),
        Expanded(
          child: FutureBuilder<List<AdminTrip>>(
            future: _future,
            builder: (context, snapshot) {
              if (snapshot.connectionState == ConnectionState.waiting && !snapshot.hasData) {
                return const Center(child: CircularProgressIndicator());
              }
              if (snapshot.hasError) {
                return _ErrorView(error: snapshot.error!, onRetry: _refresh);
              }
              final trips = snapshot.data!;
              return RefreshIndicator(
                onRefresh: _refresh,
                child: trips.isEmpty
                    ? ListView(children: const [
                        SizedBox(height: 80),
                        Text('Gezi bulunamadı.', textAlign: TextAlign.center),
                      ])
                    : ListView.builder(
                        padding: const EdgeInsets.fromLTRB(12, 0, 12, 24),
                        itemCount: trips.length,
                        itemBuilder: (context, index) {
                          final trip = trips[index];
                          return Card(
                            child: ListTile(
                              title: Text(trip.name,
                                  style: const TextStyle(fontWeight: FontWeight.w600)),
                              subtitle: Text(
                                'Kurucu: ${trip.ownerName}\n'
                                '${_date.format(trip.startDate)} – ${_date.format(trip.endDate)} · '
                                '${trip.memberCount} üye · ${trip.placeCount} mekan · '
                                '${trip.expenseCount} harcama (${_money.format(trip.totalExpenseAmount)})',
                              ),
                              isThreeLine: true,
                              // Admin her gezide kurucu yetkisine sahip olduğu için detayı açabilir
                              onTap: () async {
                                await context.push('/trips/${trip.id}');
                                if (mounted) _refresh();
                              },
                              trailing: IconButton(
                                tooltip: 'Sil',
                                icon: const Icon(Icons.delete_outline),
                                onPressed: () => _delete(trip),
                              ),
                            ),
                          );
                        },
                      ),
              );
            },
          ),
        ),
      ],
    );
  }
}

// ---------------------------------------------------------------- Ortak

class _Badge extends StatelessWidget {
  const _Badge({required this.text, this.error = false});

  final String text;
  final bool error;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(
        color: error ? scheme.errorContainer : scheme.secondaryContainer,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Text(
        text,
        style: TextStyle(
          fontSize: 12,
          color: error ? scheme.onErrorContainer : scheme.onSecondaryContainer,
        ),
      ),
    );
  }
}

class _ErrorView extends StatelessWidget {
  const _ErrorView({required this.error, required this.onRetry});

  final Object error;
  final Future<void> Function() onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(TripService.errorMessage(error), textAlign: TextAlign.center),
            const SizedBox(height: 12),
            OutlinedButton(onPressed: onRetry, child: const Text('Tekrar dene')),
          ],
        ),
      ),
    );
  }
}
