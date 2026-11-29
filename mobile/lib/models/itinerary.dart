import 'place.dart';

/// Bir gezinin gün gün planı (GET /api/trips/{id}/itinerary)
class Itinerary {
  final int tripId;
  final String tripName;
  final DateTime startDate;
  final int dayCount;

  /// Giriş yapan kullanıcı planı değiştirebilir mi? (Kurucu ve Düzenleyici)
  final bool canEdit;
  final List<ItineraryDay> days;

  const Itinerary({
    required this.tripId,
    required this.tripName,
    required this.startDate,
    required this.dayCount,
    required this.canEdit,
    required this.days,
  });

  factory Itinerary.fromJson(Map<String, dynamic> json) {
    return Itinerary(
      tripId: json['tripId'] as int,
      tripName: json['tripName'] as String,
      startDate: DateTime.parse(json['startDate'] as String),
      dayCount: json['dayCount'] as int,
      canEdit: json['canEdit'] as bool? ?? false,
      days: (json['days'] as List<dynamic>)
          .map((d) => ItineraryDay.fromJson(d as Map<String, dynamic>))
          .toList(),
    );
  }

  /// Bir mekan planın herhangi bir gününde var mı?
  bool containsPlace(int placeId) =>
      days.any((day) => day.items.any((item) => item.placeId == placeId));
}

class ItineraryDay {
  final int dayNumber;
  final DateTime date;

  /// Gün içindeki sıraya göre (sürükle-bırak ile değişebildiği için değiştirilebilir liste)
  final List<ItineraryEntry> items;

  ItineraryDay({required this.dayNumber, required this.date, required this.items});

  factory ItineraryDay.fromJson(Map<String, dynamic> json) {
    return ItineraryDay(
      dayNumber: json['dayNumber'] as int,
      date: DateTime.parse(json['date'] as String),
      items: (json['items'] as List<dynamic>)
          .map((i) => ItineraryEntry.fromJson(i as Map<String, dynamic>))
          .toList(),
    );
  }
}

/// Plandaki bir kayıt: hangi gün, kaçıncı sırada, hangi mekan
class ItineraryEntry {
  final int id;
  final int dayNumber;
  final int orderIndex;

  /// "09:30" biçiminde; saat verilmediyse null
  final String? startTime;
  final String? note;
  final int placeId;
  final String placeName;
  final String placeCategory;
  final double latitude;
  final double longitude;

  const ItineraryEntry({
    required this.id,
    required this.dayNumber,
    required this.orderIndex,
    this.startTime,
    this.note,
    required this.placeId,
    required this.placeName,
    required this.placeCategory,
    required this.latitude,
    required this.longitude,
  });

  factory ItineraryEntry.fromJson(Map<String, dynamic> json) {
    return ItineraryEntry(
      id: json['id'] as int,
      dayNumber: json['dayNumber'] as int,
      orderIndex: json['orderIndex'] as int,
      startTime: json['startTime'] as String?,
      note: json['note'] as String?,
      placeId: json['placeId'] as int,
      placeName: json['placeName'] as String,
      placeCategory: json['placeCategory'] as String,
      latitude: (json['latitude'] as num).toDouble(),
      longitude: (json['longitude'] as num).toDouble(),
    );
  }

  PlaceCategoryInfo get categoryInfo => PlaceCategoryInfo.of(placeCategory);
}
