import 'package:dio/dio.dart';

import '../models/expense.dart';

class ExpenseService {
  /// Dio, ApiClient'tan gelir; böylece token her isteğe otomatik eklenir.
  ExpenseService(this._dio);

  final Dio _dio;

  /// Gezinin harcamaları (en yeni tarih en üstte)
  Future<List<Expense>> getExpenses(int tripId) async {
    final response = await _dio.get<List<dynamic>>('/api/trips/$tripId/expenses');
    return response.data!
        .map((json) => Expense.fromJson(json as Map<String, dynamic>))
        .toList();
  }

  Future<Expense> getExpense(int id) async {
    final response = await _dio.get<Map<String, dynamic>>('/api/expenses/$id');
    return Expense.fromJson(response.data!);
  }

  Future<Expense> createExpense(int tripId, ExpenseInput input) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/trips/$tripId/expenses',
      data: input.toJson(),
    );
    return Expense.fromJson(response.data!);
  }

  Future<void> updateExpense(int id, ExpenseInput input) async {
    await _dio.put<void>('/api/expenses/$id', data: input.toJson());
  }

  Future<void> deleteExpense(int id) async {
    await _dio.delete<void>('/api/expenses/$id');
  }

  /// Kim ne ödedi, kimin borcu ne, kim kime ne kadar ödemeli
  Future<ExpenseSummary> getSummary(int tripId) async {
    final response =
        await _dio.get<Map<String, dynamic>>('/api/trips/$tripId/expenses/summary');
    return ExpenseSummary.fromJson(response.data!);
  }
}
