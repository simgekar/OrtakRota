import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:intl/intl.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';

import '../models/itinerary.dart';
import '../models/place.dart';
import '../services/itinerary_service.dart';
import '../services/place_service.dart';
import '../services/trip_service.dart';
import '../widgets/osm_map.dart';

/// Günlük plan: her gün için bir sekme; mekanlar sürükle-bırak ile sıralanır
class ItineraryScreen extends StatefulWidget {
  const ItineraryScreen({super.key, required this.tripId});

  final int tripId;

  @override
  State<ItineraryScreen> createState() => _ItineraryScreenState();
}

class _ItineraryScreenState extends State<ItineraryScreen> {
  Itinerary? _itinerary;
  bool _isLoading = true;
  bool _showMap = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final service = context.read<ItineraryService>();
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final itinerary = await service.getItinerary(widget.tripId);
      if (mounted) setState(() => _itinerary = itinerary);
    } catch (error) {
      if (mounted) setState(() => _error = TripService.errorMessage(error));
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  void _showMessage(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  /// Sürükle-bırak: önce ekranda sırayı değiştirir, sonra API'ye kaydeder
  Future<void> _reorder(ItineraryDay day, int oldIndex, int newIndex) async {
    final service = context.read<ItineraryService>();
    if (newIndex > oldIndex) newIndex -= 1;
    if (oldIndex == newIndex) return;

    setState(() {
      final moved = day.items.removeAt(oldIndex);
      day.items.insert(newIndex, moved);
    });
    try {
      await service.reorder(widget.tripId, day.dayNumber, [for (final i in day.items) i.id]);
    } catch (error) {
      _showMessage(TripService.errorMessage(error));
      if (mounted) _load(); // kaydedilemediyse sunucudaki sıraya dön
    }
  }

  /// Fikir havuzundan bir mekan seçip seçilen günün sonuna ekler
  Future<void> _addPlace(int dayNumber) async {
    final itinerary = _itinerary!;
    final placeService = context.read<PlaceService>();
    final itineraryService = context.read<ItineraryService>();

    final place = await showModalBottomSheet<Place>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (_) => _PlacePickerSheet(
        loadPlaces: () => placeService.getPlaces(widget.tripId),
        isPlanned: itinerary.containsPlace,
      ),
    );
    if (place == null || !mounted) return;

    final details = await showDialog<_EntryDetails>(
      context: context,
      builder: (_) => _EntryDialog(
        title: place.name,
        dayCount: itinerary.days.length,
        initialDay: dayNumber,
      ),
    );
    if (details == null) return;

    try {
      await itineraryService.addItem(
        widget.tripId,
        placeId: place.id,
        dayNumber: details.dayNumber,
        startTime: details.startTime,
        note: details.note,
      );
      _showMessage('${place.name}, ${details.dayNumber}. güne eklendi.');
      if (mounted) _load();
    } catch (error) {
      _showMessage(TripService.errorMessage(error));
    }
  }

  Future<void> _editEntry(ItineraryEntry entry) async {
    final service = context.read<ItineraryService>();
    final details = await showDialog<_EntryDetails>(
      context: context,
      builder: (_) => _EntryDialog(
        title: entry.placeName,
        dayCount: _itinerary!.days.length,
        initialDay: entry.dayNumber,
        initialTime: entry.startTime,
        initialNote: entry.note,
      ),
    );
    if (details == null) return;

    try {
      await service.updateItem(entry.id,
          dayNumber: details.dayNumber, startTime: details.startTime, note: details.note);
      _showMessage(details.dayNumber == entry.dayNumber
          ? 'Plan güncellendi.'
          : '${entry.placeName}, ${details.dayNumber}. güne taşındı.');
      if (mounted) _load();
    } catch (error) {
      _showMessage(TripService.errorMessage(error));
    }
  }

  Future<void> _removeEntry(ItineraryEntry entry) async {
    final service = context.read<ItineraryService>();
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Plandan çıkar'),
        content: Text('${entry.placeName} plandan çıkarılsın mı? Mekan fikir havuzunda kalır.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Çıkar'),
          ),
        ],
      ),
    );
    if (ok != true) return;

    try {
      await service.deleteItem(entry.id);
      _showMessage('${entry.placeName} plandan çıkarıldı.');
      if (mounted) _load();
    } catch (error) {
      _showMessage(TripService.errorMessage(error));
    }
  }

  @override
  Widget build(BuildContext context) {
    final itinerary = _itinerary;

    if (itinerary == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Günlük Plan')),
        body: Center(
          child: _isLoading
              ? const CircularProgressIndicator()
              : Padding(
                  padding: const EdgeInsets.all(24),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(_error ?? 'Plan yüklenemedi.', textAlign: TextAlign.center),
                      const SizedBox(height: 12),
                      OutlinedButton(onPressed: _load, child: const Text('Tekrar dene')),
                    ],
                  ),
                ),
        ),
      );
    }

    final dayFormat = DateFormat('dd.MM');

    return DefaultTabController(
      // Gün sayısı değişirse sekmeler yeniden kurulur
      key: ValueKey(itinerary.days.length),
      length: itinerary.days.length,
      child: Scaffold(
        appBar: AppBar(
          title: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('Günlük Plan'),
              Text(itinerary.tripName, style: Theme.of(context).textTheme.bodySmall),
            ],
          ),
          actions: [
            IconButton(
              tooltip: _showMap ? 'Liste' : 'Günün rotası',
              icon: Icon(_showMap ? Icons.view_list_outlined : Icons.route_outlined),
              onPressed: () => setState(() => _showMap = !_showMap),
            ),
          ],
          bottom: TabBar(
            isScrollable: true,
            tabAlignment: TabAlignment.start,
            tabs: [
              for (final day in itinerary.days)
                Tab(text: 'Gün ${day.dayNumber} · ${dayFormat.format(day.date)}'),
            ],
          ),
        ),
        floatingActionButton: itinerary.canEdit
            ? Builder(
                // Seçili sekmenin gününe eklemek için sekme kontrolcüsüne bu context ile ulaşılır
                builder: (tabContext) => FloatingActionButton.extended(
                  onPressed: () {
                    final index = DefaultTabController.of(tabContext).index;
                    _addPlace(itinerary.days[index].dayNumber);
                  },
                  icon: const Icon(Icons.add),
                  label: const Text('Mekan Ekle'),
                ),
              )
            : null,
        body: TabBarView(
          children: [
            for (final day in itinerary.days)
              _showMap
                  ? _DayMap(key: ValueKey('map-${day.dayNumber}'), day: day)
                  : _DayList(
                      day: day,
                      canEdit: itinerary.canEdit,
                      onRefresh: _load,
                      onReorder: (oldIndex, newIndex) => _reorder(day, oldIndex, newIndex),
                      onEdit: _editEntry,
                      onRemove: _removeEntry,
                    ),
          ],
        ),
      ),
    );
  }
}

class _DayList extends StatelessWidget {
  const _DayList({
    required this.day,
    required this.canEdit,
    required this.onRefresh,
    required this.onReorder,
    required this.onEdit,
    required this.onRemove,
  });

  final ItineraryDay day;
  final bool canEdit;
  final Future<void> Function() onRefresh;
  final void Function(int oldIndex, int newIndex) onReorder;
  final ValueChanged<ItineraryEntry> onEdit;
  final ValueChanged<ItineraryEntry> onRemove;

  @override
  Widget build(BuildContext context) {
    if (day.items.isEmpty) {
      return RefreshIndicator(
        onRefresh: onRefresh,
        child: ListView(
          children: [
            const SizedBox(height: 100),
            const Icon(Icons.event_note_outlined, size: 64),
            const SizedBox(height: 12),
            Text('${day.dayNumber}. gün için henüz plan yok.', textAlign: TextAlign.center),
            if (canEdit) ...[
              const SizedBox(height: 4),
              const Text('"Mekan Ekle" ile fikir havuzundan seç.', textAlign: TextAlign.center),
            ],
          ],
        ),
      );
    }

    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ReorderableListView.builder(
        padding: const EdgeInsets.fromLTRB(12, 12, 12, 88),
        buildDefaultDragHandles: false,
        itemCount: day.items.length,
        onReorder: canEdit ? onReorder : (_, _) {},
        itemBuilder: (context, index) {
          final entry = day.items[index];
          return _EntryTile(
            key: ValueKey(entry.id),
            index: index,
            entry: entry,
            canEdit: canEdit,
            onEdit: () => onEdit(entry),
            onRemove: () => onRemove(entry),
          );
        },
      ),
    );
  }
}

class _EntryTile extends StatelessWidget {
  const _EntryTile({
    super.key,
    required this.index,
    required this.entry,
    required this.canEdit,
    required this.onEdit,
    required this.onRemove,
  });

  final int index;
  final ItineraryEntry entry;
  final bool canEdit;
  final VoidCallback onEdit;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final info = entry.categoryInfo;
    final details = [
      if (entry.startTime != null) entry.startTime!,
      info.label,
    ].join(' · ');

    return Card(
      margin: const EdgeInsets.only(bottom: 8),
      child: ListTile(
        leading: CircleAvatar(
          backgroundColor: info.color.withValues(alpha: 0.15),
          foregroundColor: info.color,
          child: Text('${index + 1}', style: const TextStyle(fontWeight: FontWeight.bold)),
        ),
        title: Text(entry.placeName),
        subtitle: Text(
          entry.note == null || entry.note!.isEmpty ? details : '$details\n${entry.note}',
        ),
        isThreeLine: entry.note != null && entry.note!.isNotEmpty,
        trailing: canEdit
            ? Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  PopupMenuButton<String>(
                    onSelected: (value) => value == 'edit' ? onEdit() : onRemove(),
                    itemBuilder: (context) => const [
                      PopupMenuItem(value: 'edit', child: Text('Saat / not / gün değiştir')),
                      PopupMenuItem(value: 'remove', child: Text('Plandan çıkar')),
                    ],
                  ),
                  // Tutup sürükleyerek sıralama
                  ReorderableDragStartListener(
                    index: index,
                    child: const Padding(
                      padding: EdgeInsets.all(8),
                      child: Icon(Icons.drag_handle),
                    ),
                  ),
                ],
              )
            : null,
      ),
    );
  }
}

/// Günün rotası: mekanlar sıra numarasıyla işaretlenir ve sırayla çizgiyle birleştirilir
class _DayMap extends StatelessWidget {
  const _DayMap({super.key, required this.day});

  final ItineraryDay day;

  @override
  Widget build(BuildContext context) {
    if (day.items.isEmpty) {
      return Center(child: Text('${day.dayNumber}. gün için haritada gösterilecek mekan yok.'));
    }

    final points = [for (final e in day.items) LatLng(e.latitude, e.longitude)];
    final color = Theme.of(context).colorScheme.primary;

    return FlutterMap(
      options: MapOptions(
        initialCenter: points.first,
        initialZoom: 13,
        initialCameraFit: points.length > 1
            ? CameraFit.coordinates(
                coordinates: points,
                padding: const EdgeInsets.all(56),
                maxZoom: 15,
              )
            : null,
      ),
      children: [
        osmTileLayer(),
        PolylineLayer(
          polylines: [
            Polyline(points: points, strokeWidth: 4, color: color.withValues(alpha: 0.7)),
          ],
        ),
        MarkerLayer(
          markers: [
            for (var i = 0; i < day.items.length; i++)
              Marker(
                point: points[i],
                width: 36,
                height: 36,
                child: Tooltip(
                  message: day.items[i].placeName,
                  child: CircleAvatar(
                    backgroundColor: color,
                    foregroundColor: Colors.white,
                    child: Text('${i + 1}', style: const TextStyle(fontWeight: FontWeight.bold)),
                  ),
                ),
              ),
          ],
        ),
        osmAttribution(),
      ],
    );
  }
}

/// Plana eklenecek mekanı fikir havuzundan seçme penceresi
class _PlacePickerSheet extends StatelessWidget {
  const _PlacePickerSheet({required this.loadPlaces, required this.isPlanned});

  final Future<List<Place>> Function() loadPlaces;
  final bool Function(int placeId) isPlanned;

  @override
  Widget build(BuildContext context) {
    return SafeArea(
      child: SizedBox(
        height: MediaQuery.of(context).size.height * 0.6,
        child: FutureBuilder<List<Place>>(
          future: loadPlaces(),
          builder: (context, snapshot) {
            if (snapshot.connectionState == ConnectionState.waiting) {
              return const Center(child: CircularProgressIndicator());
            }
            if (snapshot.hasError) {
              return Center(child: Text(TripService.errorMessage(snapshot.error!)));
            }
            final places = snapshot.data!;
            if (places.isEmpty) {
              return const Center(
                child: Padding(
                  padding: EdgeInsets.all(24),
                  child: Text('Fikir havuzunda mekan yok. Önce Fikir Havuzu\'ndan mekan öner.',
                      textAlign: TextAlign.center),
                ),
              );
            }
            return ListView(
              children: [
                const Padding(
                  padding: EdgeInsets.fromLTRB(16, 0, 16, 8),
                  child: Text('Fikir havuzundan mekan seç (en çok oy alan en üstte)'),
                ),
                for (final place in places)
                  ListTile(
                    leading: Icon(place.categoryInfo.icon, color: place.categoryInfo.color),
                    title: Text(place.name),
                    subtitle: Text('${place.categoryInfo.label} · ${place.score} puan'),
                    trailing: isPlanned(place.id) ? const Chip(label: Text('Planda')) : null,
                    onTap: () => Navigator.of(context).pop(place),
                  ),
              ],
            );
          },
        ),
      ),
    );
  }
}

/// Plan kaydının günü, saati ve notu
class _EntryDetails {
  final int dayNumber;
  final String? startTime;
  final String? note;

  const _EntryDetails(this.dayNumber, this.startTime, this.note);
}

class _EntryDialog extends StatefulWidget {
  const _EntryDialog({
    required this.title,
    required this.dayCount,
    required this.initialDay,
    this.initialTime,
    this.initialNote,
  });

  final String title;
  final int dayCount;
  final int initialDay;
  final String? initialTime;
  final String? initialNote;

  @override
  State<_EntryDialog> createState() => _EntryDialogState();
}

class _EntryDialogState extends State<_EntryDialog> {
  late int _day = widget.initialDay.clamp(1, widget.dayCount);
  late String? _time = widget.initialTime;
  late final _noteController = TextEditingController(text: widget.initialNote ?? '');

  @override
  void dispose() {
    _noteController.dispose();
    super.dispose();
  }

  Future<void> _pickTime() async {
    final parts = (_time ?? '09:00').split(':');
    final picked = await showTimePicker(
      context: context,
      initialTime: TimeOfDay(hour: int.parse(parts[0]), minute: int.parse(parts[1])),
      helpText: 'Saat seç',
      builder: (context, child) => MediaQuery(
        data: MediaQuery.of(context).copyWith(alwaysUse24HourFormat: true),
        child: child!,
      ),
    );
    if (picked != null) {
      setState(() => _time =
          '${picked.hour.toString().padLeft(2, '0')}:${picked.minute.toString().padLeft(2, '0')}');
    }
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text(widget.title),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            DropdownButtonFormField<int>(
              initialValue: _day,
              decoration: const InputDecoration(labelText: 'Gün'),
              items: [
                for (var d = 1; d <= widget.dayCount; d++)
                  DropdownMenuItem(value: d, child: Text('$d. gün')),
              ],
              onChanged: (value) => setState(() => _day = value ?? _day),
            ),
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: _pickTime,
                    icon: const Icon(Icons.schedule),
                    label: Text(_time ?? 'Saat ekle (isteğe bağlı)'),
                  ),
                ),
                if (_time != null)
                  IconButton(
                    tooltip: 'Saati kaldır',
                    icon: const Icon(Icons.clear),
                    onPressed: () => setState(() => _time = null),
                  ),
              ],
            ),
            const SizedBox(height: 16),
            TextField(
              controller: _noteController,
              maxLength: 250,
              maxLines: 2,
              decoration: const InputDecoration(
                labelText: 'Not (isteğe bağlı)',
                hintText: 'Örn. bilet önceden alınmalı',
              ),
            ),
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('Vazgeç'),
        ),
        FilledButton(
          onPressed: () {
            final note = _noteController.text.trim();
            Navigator.of(context).pop(_EntryDetails(_day, _time, note.isEmpty ? null : note));
          },
          child: const Text('Kaydet'),
        ),
      ],
    );
  }
}
