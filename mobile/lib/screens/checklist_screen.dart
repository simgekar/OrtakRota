import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../models/checklist.dart';
import '../services/checklist_service.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';
import '../utils/validators.dart';

/// Gezinin ortak "Yanımıza Alınacaklar" listesi.
/// Kurucu ve Düzenleyici madde ekler, işaretler, düzenler ve siler; İzleyici yalnızca görür.
class ChecklistScreen extends StatefulWidget {
  const ChecklistScreen({super.key, required this.tripId});

  final int tripId;

  @override
  State<ChecklistScreen> createState() => _ChecklistScreenState();
}

class _ChecklistScreenState extends State<ChecklistScreen> {
  final _formKey = GlobalKey<FormState>();
  final _textController = TextEditingController();
  final _textFocus = FocusNode();

  Checklist? _checklist;
  List<ChecklistItem> _items = [];
  Object? _error;
  bool _isLoading = true;
  bool _isAdding = false;

  /// İşaretleme isteği süren maddeler (aynı maddeye art arda basılmasın)
  final Set<int> _busy = {};

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _textController.dispose();
    _textFocus.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final service = context.read<ChecklistService>();
    try {
      final checklist = await service.getChecklist(widget.tripId);
      if (!mounted) return;
      setState(() {
        _checklist = checklist;
        _items = List.of(checklist.items);
        _error = null;
      });
    } catch (error) {
      if (mounted) setState(() => _error = error);
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  /// Yapılmamışlar üstte, tamamlananlar altta kalacak şekilde sıralar (eklenme sırası korunur)
  void _sort() {
    final open = _items.where((i) => !i.isDone).toList();
    final done = _items.where((i) => i.isDone).toList();
    _items = [...open, ...done];
  }

  void _showError(Object error) {
    ScaffoldMessenger.of(context)
        .showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
  }

  Future<void> _add() async {
    if (!_formKey.currentState!.validate()) return;
    final service = context.read<ChecklistService>();
    final text = _textController.text.trim();
    setState(() => _isAdding = true);
    try {
      final item = await service.addItem(widget.tripId, text);
      if (!mounted) return;
      setState(() {
        _items.add(item);
        _sort();
        _textController.clear();
      });
      _textFocus.requestFocus();
    } catch (error) {
      if (mounted) _showError(error);
    } finally {
      if (mounted) setState(() => _isAdding = false);
    }
  }

  /// Önce ekranda işaretlenir, sonra sunucuya gönderilir; hata olursa geri alınır.
  Future<void> _toggle(ChecklistItem item) async {
    if (_busy.contains(item.id)) return;
    final service = context.read<ChecklistService>();
    final user = context.read<AuthProvider>().user;
    final newValue = !item.isDone;
    final optimistic = ChecklistItem(
      id: item.id,
      tripId: item.tripId,
      text: item.text,
      isDone: newValue,
      checkedById: newValue ? user?.id : null,
      checkedByName: newValue ? user?.fullName : null,
    );

    setState(() {
      _busy.add(item.id);
      _replace(optimistic);
    });
    try {
      final saved = await service.setDone(item.id, newValue);
      if (mounted) setState(() => _replace(saved));
    } catch (error) {
      if (!mounted) return;
      setState(() => _replace(item));
      _showError(error);
    } finally {
      if (mounted) setState(() => _busy.remove(item.id));
    }
  }

  void _replace(ChecklistItem item) {
    final index = _items.indexWhere((i) => i.id == item.id);
    if (index >= 0) _items[index] = item;
    _sort();
  }

  Future<void> _edit(ChecklistItem item) async {
    final service = context.read<ChecklistService>();
    final controller = TextEditingController(text: item.text);
    final dialogFormKey = GlobalKey<FormState>();
    final newText = await showDialog<String>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Maddeyi düzenle'),
        content: Form(
          key: dialogFormKey,
          child: TextFormField(
            controller: controller,
            autofocus: true,
            textCapitalization: TextCapitalization.sentences,
            decoration: const InputDecoration(labelText: 'Madde'),
            validator: Validators.checklistText,
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () {
              if (dialogFormKey.currentState!.validate()) {
                Navigator.of(dialogContext).pop(controller.text.trim());
              }
            },
            child: const Text('Kaydet'),
          ),
        ],
      ),
    );
    controller.dispose();
    if (newText == null || newText == item.text) return;

    try {
      final saved = await service.updateText(item.id, newText);
      if (mounted) setState(() => _replace(saved));
    } catch (error) {
      if (mounted) _showError(error);
    }
  }

  /// Kaydırarak silme: madde hemen kaybolur, "Geri al" ile vazgeçilebilir
  Future<void> _delete(ChecklistItem item) async {
    final service = context.read<ChecklistService>();
    final messenger = ScaffoldMessenger.of(context);
    final index = _items.indexWhere((i) => i.id == item.id);
    setState(() => _items.removeAt(index));

    var undone = false;
    final controller = messenger.showSnackBar(
      SnackBar(
        content: Text('"${item.text}" silindi.'),
        action: SnackBarAction(label: 'Geri al', onPressed: () => undone = true),
      ),
    );
    await controller.closed;

    if (undone) {
      if (mounted) {
        setState(() {
          _items.insert(index.clamp(0, _items.length), item);
          _sort();
        });
      }
      return;
    }
    try {
      await service.deleteItem(item.id);
    } catch (error) {
      if (!mounted) return;
      setState(() {
        _items.insert(index.clamp(0, _items.length), item);
        _sort();
      });
      _showError(error);
    }
  }

  Future<void> _clearDone() async {
    final service = context.read<ChecklistService>();
    final messenger = ScaffoldMessenger.of(context);
    final doneCount = _items.where((i) => i.isDone).length;
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Tamamlananları temizle'),
        content: Text('İşaretli $doneCount madde listeden silinsin mi?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Temizle'),
          ),
        ],
      ),
    );
    if (ok != true) return;
    try {
      final deleted = await service.clearDone(widget.tripId);
      if (!mounted) return;
      setState(() => _items.removeWhere((i) => i.isDone));
      messenger.showSnackBar(SnackBar(content: Text('$deleted madde temizlendi.')));
    } catch (error) {
      if (mounted) _showError(error);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final user = context.watch<AuthProvider>().user;
    final canEdit = (_checklist?.canEdit ?? false) || (user?.isAdmin ?? false);
    final total = _items.length;
    final done = _items.where((i) => i.isDone).length;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Yanımıza Alınacaklar'),
        actions: [
          if (canEdit && done > 0)
            IconButton(
              tooltip: 'Tamamlananları temizle',
              icon: const Icon(Icons.cleaning_services_outlined),
              onPressed: _clearDone,
            ),
        ],
      ),
      body: () {
        if (_isLoading) return const Center(child: CircularProgressIndicator());
        if (_error != null && _checklist == null) {
          return Center(
            child: Padding(
              padding: const EdgeInsets.all(24),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(TripService.errorMessage(_error!), textAlign: TextAlign.center),
                  const SizedBox(height: 12),
                  OutlinedButton(
                    onPressed: () {
                      setState(() => _isLoading = true);
                      _load();
                    },
                    child: const Text('Tekrar dene'),
                  ),
                ],
              ),
            ),
          );
        }

        return Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 700),
            child: Column(
              children: [
                // İlerleme
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        total == 0 ? 'Liste boş' : '$done / $total hazır',
                        style: theme.textTheme.titleMedium,
                      ),
                      const SizedBox(height: 8),
                      ClipRRect(
                        borderRadius: BorderRadius.circular(8),
                        child: LinearProgressIndicator(
                          value: total == 0 ? 0 : done / total,
                          minHeight: 10,
                        ),
                      ),
                    ],
                  ),
                ),
                // Madde ekleme
                if (canEdit)
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
                    child: Form(
                      key: _formKey,
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Expanded(
                            child: TextFormField(
                              controller: _textController,
                              focusNode: _textFocus,
                              textCapitalization: TextCapitalization.sentences,
                              textInputAction: TextInputAction.done,
                              decoration: const InputDecoration(
                                hintText: 'Örn. Pasaport, şarj aleti, güneş kremi',
                                prefixIcon: Icon(Icons.add_task),
                                isDense: true,
                              ),
                              validator: Validators.checklistText,
                              onFieldSubmitted: (_) => _add(),
                            ),
                          ),
                          const SizedBox(width: 8),
                          FilledButton(
                            onPressed: _isAdding ? null : _add,
                            style: FilledButton.styleFrom(
                                minimumSize: const Size(64, 48)),
                            child: _isAdding
                                ? const SizedBox(
                                    width: 18,
                                    height: 18,
                                    child: CircularProgressIndicator(strokeWidth: 2))
                                : const Text('Ekle'),
                          ),
                        ],
                      ),
                    ),
                  )
                else
                  const Padding(
                    padding: EdgeInsets.symmetric(horizontal: 16, vertical: 4),
                    child: Text('Bu gezide izleyicisin; listeyi yalnızca görebilirsin.'),
                  ),
                const Divider(height: 16),
                Expanded(
                  child: RefreshIndicator(
                    onRefresh: _load,
                    child: _items.isEmpty
                        ? ListView(
                            children: const [
                              SizedBox(height: 80),
                              Icon(Icons.luggage_outlined, size: 56),
                              SizedBox(height: 12),
                              Text('Henüz madde yok.', textAlign: TextAlign.center),
                              SizedBox(height: 4),
                              Text('Gezide yanınıza almanız gerekenleri buraya ekleyin.',
                                  textAlign: TextAlign.center),
                            ],
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.only(bottom: 24),
                            itemCount: _items.length,
                            itemBuilder: (context, index) {
                              final item = _items[index];
                              final tile = CheckboxListTile(
                                value: item.isDone,
                                onChanged: canEdit ? (_) => _toggle(item) : null,
                                controlAffinity: ListTileControlAffinity.leading,
                                title: Text(
                                  item.text,
                                  style: item.isDone
                                      ? TextStyle(
                                          decoration: TextDecoration.lineThrough,
                                          color: theme.colorScheme.outline,
                                        )
                                      : null,
                                ),
                                subtitle: item.isDone && item.checkedByName != null
                                    ? Text(item.checkedById == user?.id
                                        ? 'Sen işaretledin'
                                        : '${item.checkedByName} işaretledi')
                                    : null,
                                secondary: canEdit
                                    ? IconButton(
                                        tooltip: 'Düzenle',
                                        icon: const Icon(Icons.edit_outlined),
                                        onPressed: () => _edit(item),
                                      )
                                    : null,
                              );
                              if (!canEdit) return tile;
                              return Dismissible(
                                key: ValueKey(item.id),
                                direction: DismissDirection.endToStart,
                                background: Container(
                                  alignment: Alignment.centerRight,
                                  padding: const EdgeInsets.symmetric(horizontal: 24),
                                  color: theme.colorScheme.errorContainer,
                                  child: Icon(Icons.delete_outline,
                                      color: theme.colorScheme.onErrorContainer),
                                ),
                                onDismissed: (_) => _delete(item),
                                child: tile,
                              );
                            },
                          ),
                  ),
                ),
              ],
            ),
          ),
        );
      }(),
    );
  }
}
