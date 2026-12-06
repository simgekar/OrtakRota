import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:provider/provider.dart';

import '../models/expense.dart';
import '../models/trip.dart';
import '../services/expense_service.dart';
import '../services/trip_service.dart';
import '../state/auth_provider.dart';

/// Tutarları "1.500,00 ₺" biçiminde gösterir
final _money = NumberFormat.currency(locale: 'tr_TR', symbol: '₺', decimalDigits: 2);

String formatMoney(double value) => _money.format(value);

/// Gezinin ortak harcamaları ve borç özeti (iki sekme)
class ExpensesScreen extends StatefulWidget {
  const ExpensesScreen({super.key, required this.tripId});

  final int tripId;

  @override
  State<ExpensesScreen> createState() => _ExpensesScreenState();
}

class _ExpensesData {
  final Trip trip;
  final List<Expense> expenses;
  final ExpenseSummary summary;

  const _ExpensesData(this.trip, this.expenses, this.summary);
}

class _ExpensesScreenState extends State<ExpensesScreen> {
  late Future<_ExpensesData> _future;

  @override
  void initState() {
    super.initState();
    _future = _load();
  }

  Future<_ExpensesData> _load() async {
    final tripService = context.read<TripService>();
    final expenseService = context.read<ExpenseService>();
    // Üç istek aynı anda gönderilir
    final results = await Future.wait([
      tripService.getTrip(widget.tripId),
      expenseService.getExpenses(widget.tripId),
      expenseService.getSummary(widget.tripId),
    ]);
    return _ExpensesData(
      results[0] as Trip,
      results[1] as List<Expense>,
      results[2] as ExpenseSummary,
    );
  }

  Future<void> _reload() async {
    if (!mounted) return;
    final future = _load();
    setState(() => _future = future);
    try {
      await future;
    } catch (_) {
      // Hata FutureBuilder içinde gösterilir
    }
  }

  Future<void> _add() async {
    final changed = await context.push<bool>('/trips/${widget.tripId}/expenses/new');
    if (changed == true) _reload();
  }

  Future<void> _edit(Expense expense) async {
    final changed =
        await context.push<bool>('/trips/${widget.tripId}/expenses/${expense.id}/edit');
    if (changed == true) _reload();
  }

  Future<void> _delete(Expense expense) async {
    final service = context.read<ExpenseService>();
    final messenger = ScaffoldMessenger.of(context);
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Harcamayı sil'),
        content: Text('"${expense.description}" (${formatMoney(expense.amount)}) silinsin mi?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Sil'),
          ),
        ],
      ),
    );
    if (ok != true) return;
    try {
      await service.deleteExpense(expense.id);
      messenger.showSnackBar(const SnackBar(content: Text('Harcama silindi.')));
      _reload();
    } catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(TripService.errorMessage(error))));
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = context.watch<AuthProvider>().user;
    final isAdmin = user?.isAdmin ?? false;

    return DefaultTabController(
      length: 2,
      child: FutureBuilder<_ExpensesData>(
        future: _future,
        builder: (context, snapshot) {
          final data = snapshot.data;
          final canAdd = data != null && (data.trip.canEdit || isAdmin);

          return Scaffold(
            appBar: AppBar(
              title: Text(data == null ? 'Harcamalar' : '${data.trip.name} · Harcamalar'),
              bottom: const TabBar(
                tabs: [
                  Tab(icon: Icon(Icons.receipt_long_outlined), text: 'Harcamalar'),
                  Tab(icon: Icon(Icons.balance_outlined), text: 'Borç Özeti'),
                ],
              ),
            ),
            floatingActionButton: canAdd
                ? FloatingActionButton.extended(
                    onPressed: _add,
                    icon: const Icon(Icons.add),
                    label: const Text('Harcama Ekle'),
                  )
                : null,
            body: () {
              if (snapshot.connectionState == ConnectionState.waiting && data == null) {
                return const Center(child: CircularProgressIndicator());
              }
              if (snapshot.hasError) {
                return Center(
                  child: Padding(
                    padding: const EdgeInsets.all(24),
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Text(TripService.errorMessage(snapshot.error!),
                            textAlign: TextAlign.center),
                        const SizedBox(height: 12),
                        OutlinedButton(onPressed: _reload, child: const Text('Tekrar dene')),
                      ],
                    ),
                  ),
                );
              }
              final loaded = data!;
              return TabBarView(
                children: [
                  _ExpenseList(
                    expenses: loaded.expenses,
                    total: loaded.summary.totalAmount,
                    myUserId: user?.id,
                    isAdmin: isAdmin,
                    onRefresh: _reload,
                    onEdit: _edit,
                    onDelete: _delete,
                  ),
                  _SummaryView(
                    summary: loaded.summary,
                    myUserId: user?.id,
                    onRefresh: _reload,
                  ),
                ],
              );
            }(),
          );
        },
      ),
    );
  }
}

class _ExpenseList extends StatelessWidget {
  const _ExpenseList({
    required this.expenses,
    required this.total,
    required this.myUserId,
    required this.isAdmin,
    required this.onRefresh,
    required this.onEdit,
    required this.onDelete,
  });

  final List<Expense> expenses;
  final double total;
  final String? myUserId;
  final bool isAdmin;
  final Future<void> Function() onRefresh;
  final void Function(Expense) onEdit;
  final void Function(Expense) onDelete;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final dateFormat = DateFormat('dd.MM.yyyy');

    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 96),
        children: [
          Card(
            color: theme.colorScheme.primaryContainer,
            child: ListTile(
              leading: const Icon(Icons.account_balance_wallet_outlined),
              title: const Text('Toplam harcama'),
              subtitle: Text('${expenses.length} kayıt'),
              trailing: Text(formatMoney(total),
                  style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.bold)),
            ),
          ),
          const SizedBox(height: 8),
          if (expenses.isEmpty)
            const Padding(
              padding: EdgeInsets.all(32),
              child: Text(
                'Henüz harcama yok. "Harcama Ekle" ile ilk harcamayı girebilirsin.',
                textAlign: TextAlign.center,
              ),
            ),
          for (final expense in expenses)
            Card(
              child: ExpansionTile(
                leading: const CircleAvatar(child: Icon(Icons.receipt_outlined)),
                title: Text(expense.description,
                    style: const TextStyle(fontWeight: FontWeight.w600)),
                subtitle: Text(
                  '${dateFormat.format(expense.date)} · '
                  '${expense.paidById == myUserId ? 'Sen' : expense.paidByName} ödedi · '
                  '${expense.isEqualSplit ? 'eşit' : 'kişi kişi'} bölüşüm',
                ),
                trailing: Text(formatMoney(expense.amount),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold)),
                childrenPadding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
                children: [
                  for (final share in expense.shares)
                    ListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      leading: const Icon(Icons.person_outline, size: 20),
                      title: Text(share.userId == myUserId
                          ? '${share.fullName} (sen)'
                          : share.fullName),
                      trailing: Text(formatMoney(share.shareAmount)),
                    ),
                  if (expense.canEdit || isAdmin)
                    Row(
                      mainAxisAlignment: MainAxisAlignment.end,
                      children: [
                        TextButton.icon(
                          onPressed: () => onEdit(expense),
                          icon: const Icon(Icons.edit_outlined),
                          label: const Text('Düzenle'),
                        ),
                        TextButton.icon(
                          onPressed: () => onDelete(expense),
                          icon: const Icon(Icons.delete_outline),
                          label: const Text('Sil'),
                        ),
                      ],
                    ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

class _SummaryView extends StatelessWidget {
  const _SummaryView({required this.summary, required this.myUserId, required this.onRefresh});

  final ExpenseSummary summary;
  final String? myUserId;
  final Future<void> Function() onRefresh;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    const positive = Color(0xFF15803D);
    final negative = theme.colorScheme.error;

    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text('Kişi bazında durum', style: theme.textTheme.titleMedium),
          const SizedBox(height: 4),
          const Text('Bakiye = ödediği − payına düşen. Artı alacaklı, eksi borçlu demektir.'),
          const SizedBox(height: 8),
          for (final member in summary.members)
            Card(
              child: ListTile(
                leading: CircleAvatar(
                  child: Text(member.fullName.isNotEmpty ? member.fullName[0].toUpperCase() : '?'),
                ),
                title: Text(member.userId == myUserId ? '${member.fullName} (sen)' : member.fullName),
                subtitle: Text('Ödedi: ${formatMoney(member.paid)}\nPayı: ${formatMoney(member.owed)}'),
                isThreeLine: true,
                trailing: Text(
                  '${member.balance > 0 ? '+' : ''}${formatMoney(member.balance)}',
                  style: theme.textTheme.titleMedium?.copyWith(
                    fontWeight: FontWeight.bold,
                    color: member.balance > 0.004
                        ? positive
                        : member.balance < -0.004
                            ? negative
                            : null,
                  ),
                ),
              ),
            ),
          const SizedBox(height: 24),
          Text('Hesaplaşma', style: theme.textTheme.titleMedium),
          const SizedBox(height: 4),
          const Text('Herkesin ödeşmesi için gereken en az sayıda ödeme:'),
          const SizedBox(height: 8),
          if (summary.settlements.isEmpty)
            const Card(
              child: ListTile(
                leading: Icon(Icons.check_circle_outline, color: positive),
                title: Text('Herkes ödeşmiş, borç yok.'),
              ),
            ),
          for (final s in summary.settlements)
            Card(
              child: ListTile(
                leading: const Icon(Icons.swap_horiz),
                title: Text(
                  '${s.fromUserId == myUserId ? 'Sen' : s.fromName} → '
                  '${s.toUserId == myUserId ? 'sana' : s.toName}',
                ),
                subtitle: Text(s.fromUserId == myUserId
                    ? 'Bu ödemeyi senin yapman gerekiyor'
                    : s.toUserId == myUserId
                        ? 'Bu ödemeyi sen alacaksın'
                        : 'Ödeme yapılacak'),
                trailing: Text(formatMoney(s.amount),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold)),
              ),
            ),
        ],
      ),
    );
  }
}
