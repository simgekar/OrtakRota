import 'package:dio/dio.dart';

import '../models/itinerary.dart';

class ItineraryService {
  /// Dio, ApiClient'tan gelir; böylece token her isteğe otomatik eklenir.
  ItineraryService(this._dio);

  final Dio _dio;

  Future<Itinerary> getItinerary(int tripId) async {
    final response = await _dio.get<Map<String, dynamic>>('/api/trips/$tripId/itinerary');
    return Itinerary.fromJson(response.data!);
  }

  /// Mekanı seçilen günün sonuna ekler. startTime "09:30" biçiminde ya da null.
  Future<ItineraryEntry> addItem(int tripId,
      {required int placeId, required int dayNumber, String? startTime, String? note}) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/trips/$tripId/itinerary',
      data: {
        'placeId': placeId,
        'dayNumber': dayNumber,
        'startTime': startTime,
        'note': note,
      },
    );
    return ItineraryEntry.fromJson(response.data!);
  }

  /// Gün, saat veya notu günceller. Başka güne taşınırsa o günün sonuna eklenir.
  Future<ItineraryEntry> updateItem(int id,
      {required int dayNumber, String? startTime, String? note}) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/itinerary/$id',
      data: {'dayNumber': dayNumber, 'startTime': startTime, 'note': note},
    );
    return ItineraryEntry.fromJson(response.data!);
  }

  Future<void> deleteItem(int id) async {
    await _dio.delete<void>('/api/itinerary/$id');
  }

  /// Bir günün kayıtlarını verilen sıraya göre dizer (kimlikler yukarıdan aşağıya).
  Future<void> reorder(int tripId, int dayNumber, List<int> itemIds) async {
    await _dio.put<void>(
      '/api/trips/$tripId/itinerary/days/$dayNumber/order',
      data: {'itemIds': itemIds},
    );
  }
}
