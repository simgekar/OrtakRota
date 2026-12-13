/// Ortak "Yanımıza Alınacaklar" listesi (GET /api/trips/{id}/checklist)
class Checklist {
  final int tripId;
  final int totalCount;
  final int doneCount;

  /// Giriş yapan kullanıcı listeyi değiştirebilir mi? (Kurucu ve Düzenleyici)
  final bool canEdit;
  final List<ChecklistItem> items;

  const Checklist({
    required this.tripId,
    required this.totalCount,
    required this.doneCount,
    required this.canEdit,
    required this.items,
  });

  factory Checklist.fromJson(Map<String, dynamic> json) {
    return Checklist(
      tripId: json['tripId'] as int,
      totalCount: json['totalCount'] as int,
      doneCount: json['doneCount'] as int,
      canEdit: json['canEdit'] as bool? ?? false,
      items: (json['items'] as List<dynamic>)
          .map((i) => ChecklistItem.fromJson(i as Map<String, dynamic>))
          .toList(),
    );
  }
}

class ChecklistItem {
  final int id;
  final int tripId;
  final String text;
  final bool isDone;

  /// Maddeyi işaretleyen kişi (işaretli değilse null)
  final String? checkedById;
  final String? checkedByName;

  const ChecklistItem({
    required this.id,
    required this.tripId,
    required this.text,
    required this.isDone,
    this.checkedById,
    this.checkedByName,
  });

  factory ChecklistItem.fromJson(Map<String, dynamic> json) {
    return ChecklistItem(
      id: json['id'] as int,
      tripId: json['tripId'] as int,
      text: json['text'] as String,
      isDone: json['isDone'] as bool,
      checkedById: json['checkedById'] as String?,
      checkedByName: json['checkedByName'] as String?,
    );
  }
}
