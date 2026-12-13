import 'package:dio/dio.dart';

import '../models/checklist.dart';

class ChecklistService {
  /// Dio, ApiClient'tan gelir; böylece token her isteğe otomatik eklenir.
  ChecklistService(this._dio);

  final Dio _dio;

  Future<Checklist> getChecklist(int tripId) async {
    final response = await _dio.get<Map<String, dynamic>>('/api/trips/$tripId/checklist');
    return Checklist.fromJson(response.data!);
  }

  Future<ChecklistItem> addItem(int tripId, String text) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/trips/$tripId/checklist',
      data: {'text': text},
    );
    return ChecklistItem.fromJson(response.data!);
  }

  Future<ChecklistItem> updateText(int id, String text) async {
    final response =
        await _dio.put<Map<String, dynamic>>('/api/checklist/$id', data: {'text': text});
    return ChecklistItem.fromJson(response.data!);
  }

  /// Maddeyi işaretler ya da işareti kaldırır; işaretleyen kişi sunucuda kaydedilir.
  Future<ChecklistItem> setDone(int id, bool isDone) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/checklist/$id/done',
      data: {'isDone': isDone},
    );
    return ChecklistItem.fromJson(response.data!);
  }

  Future<void> deleteItem(int id) async {
    await _dio.delete<void>('/api/checklist/$id');
  }

  /// Tamamlanan maddeleri topluca siler; silinen madde sayısını döner.
  Future<int> clearDone(int tripId) async {
    final response =
        await _dio.delete<Map<String, dynamic>>('/api/trips/$tripId/checklist/done');
    return response.data!['deleted'] as int;
  }
}
