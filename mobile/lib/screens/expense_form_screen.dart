import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/expense.dart';
import '../models/trip.dart';
import '../services/expense_service.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';
import '../utils/validators.dart';
import 'expenses_screen.dart' show formatMoney;

enum _SplitMode { equal, custom }

/// Harcama ekleme ve düzenleme formu.
/// Eşit bölüşümde seçilen üyeler arasında kuruş hassasiyetinde paylaştırma API'de yapılır;
/// kişi kişi bölüşümde payların toplamı tutara eşit olmalıdır.
class ExpenseFormScreen extends StatefulWidget {
  const ExpenseFormScreen({super.key, required this.tripId, this.expenseId});

  final int tripId;
  final int? expenseId;

  bool get isEdit => expenseId != null;

  @override
  State<ExpenseFormScreen> createState() => _ExpenseFormScreenState();
}

class _ExpenseFormScreenState extends State<ExpenseFormScreen> {
  final _formKey = GlobalKey<FormState>();
  final _descriptionController = TextEditingController();
  final _amountController = TextEditingController();
  final Map<String, TextEditingController> _shareControllers = {};

  List<TripMember> _members = [];
  DateTime _date = DateTime.now();
  DateTime? _tripStart;
  DateTime? _tripEnd;
  String? _paidById;
  _SplitMode _mode = _SplitMode.equal;
  final Set<String> _participants = {};
  String? _splitError;
  bool _isLoading = true;
  bool _isSaving = false;

  @override
  void initState() {
    super.initState();
    // initState içinde ScaffoldMessenger'a erişilemez; yükleme ilk çizimden sonra başlar
    WidgetsBinding.instance.addPostFrameCallback((_) => _prepare());
  }

  @override
  void dispose() {
    _descriptionController.dispose();
    _amountController.dispose();
    for (final controller in _shareControllers.values) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> _prepare() async {
    final tripService = context.read<TripService>();
    final expenseService = context.read<ExpenseService>();
    final myId = context.read<AuthProvider>().user?.id;
    final messenger = ScaffoldMessenger.of(context);
    try {
      final trip = await tripService.getTrip(widget.tripId);
      _members = trip.members;
      _tripStart = trip.startDate;
      _tripEnd = trip.endDate;
      for (final member in _members) {
        _shareControllers[member.userId] = TextEditingController();
      }

      if (widget.isEdit) {
        final expense = await expenseService.getExpense(widget.expenseId!);
        _descriptionController.text = expense.description;
        _amountController.text = _plain(expense.amount);
        _date = expense.date;
        _paidById = expense.paidById;
        _participants.addAll(expense.shares.map((s) => s.userId));
        _mode = expense.isEqualSplit ? _SplitMode.equal : _SplitMode.custom;
        for (final share in expense.shares) {
          _shareControllers[share.userId]?.text = _plain(share.shareAmount);
        }
      } else {
        // Varsayılan: ödeyen giriş yapan kişi, tutar tüm üyelere eşit bölünür
        _paidById = _members.any((m) => m.userId == myId) ? myId : _members.firstOrNull?.userId;
        _participants.addAll(_members.map((m) => m.userId));
        // Bugün gezi tarihleri dışındaysa gezinin ilk günü seçili gelir
        final today = DateTime.now();
        if (today.isBefore(trip.startDate) || today.isAfter(trip.endDate)) {
          _date = trip.startDate;
        }
      }
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  /// 1500.0 -> "1500", 33.5 -> "33,50"
  static String _plain(double value) =>
      value == value.roundToDouble() ? value.toStringAsFixed(0) : value.toStringAsFixed(2).replaceAll('.', ',');

  double get _amount => Validators.parseAmount(_amountController.text) ?? 0;

  double get _customTotal => _shareControllers.values
      .map((c) => Validators.parseAmount(c.text) ?? 0)
      .fold(0.0, (sum, value) => sum + value);

  Future<void> _pickDate() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _date,
      firstDate: DateTime(2020),
      lastDate: DateTime(2100),
      helpText: 'Harcama tarihi',
    );
    if (picked != null) setState(() => _date = picked);
  }

  /// Tutarı seçili kişiler arasında eşit dağıtıp kişi kişi alanlarına yazar (kalan kuruş ilk kişilere)
  void _fillEqually() {
    final cents = (_amount * 100).round();
    final ids = _members.map((m) => m.userId).where(_participants.contains).toList();
    if (cents <= 0 || ids.isEmpty) return;
    final baseShare = cents ~/ ids.length;
    final remainder = cents % ids.length;
    setState(() {
      for (final member in _members) {
        final index = ids.indexOf(member.userId);
        final controller = _shareControllers[member.userId]!;
        if (index < 0) {
          controller.text = '';
        } else {
          final share = baseShare + (index < remainder ? 1 : 0);
          controller.text = _plain(share / 100);
        }
      }
    });
  }

  String? _validateSplit() {
    if (_mode == _SplitMode.equal) {
      return _participants.isEmpty ? 'Harcamaya katılan en az bir kişi seç.' : null;
    }
    final diffCents = ((_customTotal - _amount) * 100).round();
    if (_customTotal <= 0) return 'En az bir kişiye pay gir.';
    if (diffCents != 0) {
      return 'Payların toplamı (${formatMoney(_customTotal)}) harcama tutarına '
          '(${formatMoney(_amount)}) eşit olmalıdır.';
    }
    return null;
  }

  Future<void> _save() async {
    final formValid = _formKey.currentState!.validate();
    final splitError = formValid ? _validateSplit() : null;
    setState(() => _splitError = splitError);
    if (!formValid || splitError != null) return;

    final service = context.read<ExpenseService>();
    final messenger = ScaffoldMessenger.of(context);
    final router = GoRouter.of(context);

    final input = ExpenseInput(
      description: _descriptionController.text.trim(),
      amount: _amount,
      date: _date,
      paidById: _paidById!,
      participantIds: _mode == _SplitMode.equal
          ? _members.map((m) => m.userId).where(_participants.contains).toList()
          : null,
      shares: _mode == _SplitMode.custom
          ? {
              for (final member in _members)
                if ((Validators.parseAmount(_shareControllers[member.userId]!.text) ?? 0) > 0)
                  member.userId: Validators.parseAmount(_shareControllers[member.userId]!.text)!,
            }
          : null,
    );

    setState(() => _isSaving = true);
    try {
      if (widget.isEdit) {
        await service.updateExpense(widget.expenseId!, input);
        messenger.showSnackBar(const SnackBar(content: Text('Harcama güncellendi.')));
      } else {
        await service.createExpense(widget.tripId, input);
        messenger.showSnackBar(const SnackBar(content: Text('Harcama eklendi.')));
      }
      router.pop(true);
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final myId = context.watch<AuthProvider>().user?.id;
    final dateFormat = DateFormat('dd.MM.yyyy');
    final outsideTrip = _tripStart != null &&
        _tripEnd != null &&
        (_date.isBefore(_tripStart!) || _date.isAfter(_tripEnd!));

    return Scaffold(
      appBar: AppBar(title: Text(widget.isEdit ? 'Harcamayı Düzenle' : 'Harcama Ekle')),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : SafeArea(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(16),
                child: Form(
                  key: _formKey,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      TextFormField(
                        controller: _descriptionController,
                        textCapitalization: TextCapitalization.sentences,
                        decoration: const InputDecoration(
                          labelText: 'Açıklama',
                          hintText: 'Örn. Otel, akşam yemeği, müze girişi',
                          prefixIcon: Icon(Icons.notes_outlined),
                        ),
                        validator: Validators.expenseDescription,
                      ),
                      const SizedBox(height: 16),
                      TextFormField(
                        controller: _amountController,
                        keyboardType: const TextInputType.numberWithOptions(decimal: true),
                        decoration: const InputDecoration(
                          labelText: 'Tutar',
                          suffixText: '₺',
                          prefixIcon: Icon(Icons.payments_outlined),
                        ),
                        validator: Validators.expenseAmount,
                        onChanged: (_) => setState(() {}),
                      ),
                      const SizedBox(height: 16),
                      OutlinedButton.icon(
                        onPressed: _pickDate,
                        icon: const Icon(Icons.calendar_today_outlined),
                        label: Text('Tarih: ${dateFormat.format(_date)}'),
                      ),
                      if (outsideTrip)
                        Padding(
                          padding: const EdgeInsets.only(top: 4),
                          child: Text('Not: Bu tarih gezi tarihlerinin dışında.',
                              style: TextStyle(color: theme.colorScheme.tertiary)),
                        ),
                      const SizedBox(height: 16),
                      DropdownButtonFormField<String>(
                        initialValue: _paidById,
                        decoration: const InputDecoration(
                          labelText: 'Kim ödedi?',
                          prefixIcon: Icon(Icons.person_outline),
                        ),
                        items: [
                          for (final member in _members)
                            DropdownMenuItem(
                              value: member.userId,
                              child: Text(member.userId == myId
                                  ? '${member.fullName} (sen)'
                                  : member.fullName),
                            ),
                        ],
                        onChanged: (value) => setState(() => _paidById = value),
                        validator: (value) => value == null ? 'Ödeyen kişiyi seç.' : null,
                      ),
                      const SizedBox(height: 24),
                      Text('Bölüşüm', style: theme.textTheme.titleMedium),
                      const SizedBox(height: 8),
                      SegmentedButton<_SplitMode>(
                        segments: const [
                          ButtonSegment(
                              value: _SplitMode.equal,
                              icon: Icon(Icons.drag_handle),
                              label: Text('Eşit')),
                          ButtonSegment(
                              value: _SplitMode.custom,
                              icon: Icon(Icons.tune),
                              label: Text('Kişi kişi')),
                        ],
                        selected: {_mode},
                        onSelectionChanged: (selection) {
                          setState(() {
                            _mode = selection.first;
                            _splitError = null;
                          });
                          // Kişi kişiye geçerken alanlar boşsa eşit paylarla doldurulur
                          if (_mode == _SplitMode.custom && _customTotal == 0) _fillEqually();
                        },
                      ),
                      const SizedBox(height: 8),
                      if (_mode == _SplitMode.equal) ..._equalSection(myId) else ..._customSection(myId),
                      if (_splitError != null)
                        Padding(
                          padding: const EdgeInsets.only(top: 8),
                          child: Text(_splitError!,
                              style: TextStyle(color: theme.colorScheme.error)),
                        ),
                      const SizedBox(height: 24),
                      FilledButton.icon(
                        onPressed: _isSaving ? null : _save,
                        icon: _isSaving
                            ? const SizedBox(
                                width: 18,
                                height: 18,
                                child: CircularProgressIndicator(strokeWidth: 2))
                            : const Icon(Icons.check),
                        label: Text(widget.isEdit ? 'Kaydet' : 'Harcamayı Ekle'),
                      ),
                    ],
                  ),
                ),
              ),
            ),
    );
  }

  List<Widget> _equalSection(String? myId) {
    final count = _participants.length;
    final perPerson = count == 0 ? 0.0 : _amount / count;
    return [
      Text(count == 0
          ? 'Harcamaya katılanları seç.'
          : '$count kişi · kişi başı yaklaşık ${formatMoney(perPerson)}'),
      for (final member in _members)
        CheckboxListTile(
          contentPadding: EdgeInsets.zero,
          value: _participants.contains(member.userId),
          title: Text(member.userId == myId ? '${member.fullName} (sen)' : member.fullName),
          onChanged: (checked) => setState(() {
            if (checked == true) {
              _participants.add(member.userId);
            } else {
              _participants.remove(member.userId);
            }
          }),
        ),
    ];
  }

  List<Widget> _customSection(String? myId) {
    final remaining = _amount - _customTotal;
    final theme = Theme.of(context);
    return [
      Row(
        children: [
          Expanded(
            child: Text(
              'Dağıtılan: ${formatMoney(_customTotal)} / ${formatMoney(_amount)}'
              '${(remaining * 100).round() == 0 ? ' · tamam' : ' · kalan ${formatMoney(remaining)}'}',
              style: TextStyle(
                color: (remaining * 100).round() == 0
                    ? const Color(0xFF15803D)
                    : theme.colorScheme.tertiary,
              ),
            ),
          ),
          TextButton(onPressed: _fillEqually, child: const Text('Eşit dağıt')),
        ],
      ),
      const SizedBox(height: 8),
      for (final member in _members)
        Padding(
          padding: const EdgeInsets.only(bottom: 12),
          child: TextFormField(
            controller: _shareControllers[member.userId],
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            decoration: InputDecoration(
              labelText: member.userId == myId ? '${member.fullName} (sen)' : member.fullName,
              suffixText: '₺',
              isDense: true,
            ),
            validator: Validators.shareAmount,
            onChanged: (_) => setState(() {}),
          ),
        ),
    ];
  }
}
