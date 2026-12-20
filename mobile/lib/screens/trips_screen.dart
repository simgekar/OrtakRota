import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/trip.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';
import '../utils/responsive.dart';
import '../widgets/state_views.dart';

class TripsScreen extends StatefulWidget {
  const TripsScreen({super.key});

  @override
  State<TripsScreen> createState() => _TripsScreenState();
}

class _TripsScreenState extends State<TripsScreen> {
  late Future<List<Trip>> _tripsFuture;

  @override
  void initState() {
    super.initState();
    _tripsFuture = context.read<TripService>().getTrips();
  }

  Future<void> _refresh() async {
    if (!mounted) return;
    setState(() {
      _tripsFuture = context.read<TripService>().getTrips();
    });
    await _tripsFuture.catchError((_) => <Trip>[]);
  }

  Future<void> _createTrip() async {
    final created = await context.push<bool>('/trips/new');
    if (created == true && mounted) _refresh();
  }

  // Davet koduyla katılınca liste yenilenir ve katılınan gezinin detayı açılır
  Future<void> _joinTrip() async {
    final tripId = await context.push<int>('/trips/join');
    if (tripId == null || !mounted) return;
    _refresh();
    await context.push('/trips/$tripId');
    if (mounted) _refresh();
  }

  Future<void> _openTrip(int id) async {
    await context.push('/trips/$id');
    // Detayda düzenleme, silme veya ayrılma olmuş olabilir
    if (mounted) _refresh();
  }

  @override
  Widget build(BuildContext context) {
    final user = context.watch<AuthProvider>().user;

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text('Gezilerim'),
            if (user != null)
              Text(
                user.isAdmin ? '${user.fullName} · Yönetici' : user.fullName,
                style: Theme.of(context).textTheme.bodySmall,
              ),
          ],
        ),
        actions: [
          if (user?.isAdmin ?? false)
            IconButton(
              tooltip: 'Yönetim paneli',
              icon: const Icon(Icons.admin_panel_settings_outlined),
              onPressed: () async {
                await context.push('/admin');
                // Panelde gezi silinmiş olabilir
                if (mounted) _refresh();
              },
            ),
          IconButton(
            tooltip: 'Koda katıl',
            icon: const Icon(Icons.group_add_outlined),
            onPressed: _joinTrip,
          ),
          IconButton(
            tooltip: 'Yenile',
            icon: const Icon(Icons.refresh),
            onPressed: _refresh,
          ),
          IconButton(
            tooltip: 'Profilim',
            icon: const Icon(Icons.account_circle_outlined),
            onPressed: () => context.push('/profile'),
          ),
          IconButton(
            tooltip: 'Çıkış',
            icon: const Icon(Icons.logout),
            // Çıkış yapılınca router kullanıcıyı giriş ekranına yönlendirir
            onPressed: () => context.read<AuthProvider>().logout(),
          ),
        ],
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _createTrip,
        icon: const Icon(Icons.add),
        label: const Text('Yeni Gezi'),
      ),
      body: FutureBuilder<List<Trip>>(
        future: _tripsFuture,
        builder: (context, snapshot) {
          if (snapshot.connectionState == ConnectionState.waiting) {
            return const LoadingView(message: 'Gezilerin yükleniyor...');
          }
          if (snapshot.hasError) {
            return ErrorView(error: snapshot.error!, onRetry: _refresh);
          }

          final trips = snapshot.data!;
          if (trips.isEmpty) {
            return RefreshIndicator(
              onRefresh: _refresh,
              child: LayoutBuilder(
                builder: (context, constraints) => SingleChildScrollView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  child: SizedBox(
                    height: constraints.maxHeight,
                    child: EmptyView(
                      icon: Icons.luggage_outlined,
                      title: 'Henüz bir gezin yok.',
                      message: '"Yeni Gezi" ile oluştur ya da davet koduyla katıl.',
                      action: OutlinedButton.icon(
                        onPressed: _joinTrip,
                        icon: const Icon(Icons.group_add_outlined),
                        label: const Text('Davet koduyla katıl'),
                      ),
                    ),
                  ),
                ),
              ),
            );
          }

          // Telefonda tek sütun liste, tablette 2, geniş ekranda 3 sütunlu ızgara
          return RefreshIndicator(
            onRefresh: _refresh,
            child: LayoutBuilder(
              builder: (context, constraints) {
                final columns = Responsive.columnsFor(constraints.maxWidth);
                if (columns == 1) {
                  return ListView.builder(
                    padding: const EdgeInsets.fromLTRB(12, 12, 12, 88),
                    itemCount: trips.length,
                    itemBuilder: (context, index) => _TripCard(
                      trip: trips[index],
                      onTap: () => _openTrip(trips[index].id),
                    ),
                  );
                }
                return Center(
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 1200),
                    child: GridView.builder(
                      padding: const EdgeInsets.fromLTRB(16, 16, 16, 96),
                      gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
                        crossAxisCount: columns,
                        mainAxisExtent: 170,
                        crossAxisSpacing: 12,
                        mainAxisSpacing: 0,
                      ),
                      itemCount: trips.length,
                      itemBuilder: (context, index) => _TripCard(
                        trip: trips[index],
                        onTap: () => _openTrip(trips[index].id),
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

class _TripCard extends StatelessWidget {
  const _TripCard({required this.trip, required this.onTap});

  final Trip trip;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final dateFormat = DateFormat('dd.MM.yyyy');

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(trip.name,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: theme.textTheme.titleLarge
                      ?.copyWith(fontWeight: FontWeight.w600)),
              const SizedBox(height: 6),
              Row(
                children: [
                  const Icon(Icons.calendar_today_outlined, size: 16),
                  const SizedBox(width: 6),
                  Text('${dateFormat.format(trip.startDate)} – '
                      '${dateFormat.format(trip.endDate)} '
                      '(${trip.dayCount} gün)'),
                ],
              ),
              const SizedBox(height: 4),
              Row(
                children: [
                  const Icon(Icons.group_outlined, size: 16),
                  const SizedBox(width: 6),
                  Expanded(
                    child: Text(
                      '${trip.memberCount} üye · Kurucu: ${trip.ownerName}',
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  if (trip.myRole != null)
                    Text(roleLabelOf(trip.myRole), style: theme.textTheme.labelMedium),
                ],
              ),
              if (trip.description != null && trip.description!.isNotEmpty) ...[
                const SizedBox(height: 8),
                Text(
                  trip.description!,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: theme.textTheme.bodySmall,
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
