import 'package:dio/dio.dart';

import '../config/api_config.dart';

/// Hatanın türü: ekranda hangi simge ve başlığın gösterileceğini belirler.
enum ApiErrorKind { offline, timeout, unauthorized, forbidden, notFound, validation, server, unknown }

/// API'den (ya da bağlantıdan) gelen hatayı kullanıcıya gösterilecek Türkçe bilgiye çevirir.
/// API hataları ProblemDetails biçimindedir: { "title", "detail", "status", "errors" }.
class ApiError {
  ApiError._(this.kind, this.title, this.message);

  final ApiErrorKind kind;

  /// Kısa başlık (örn. "Bağlantı yok")
  final String title;

  /// Ayrıntılı açıklama
  final String message;

  factory ApiError.from(Object error) {
    if (error is! DioException) {
      return ApiError._(ApiErrorKind.unknown, 'Bir şeyler ters gitti', 'Beklenmeyen bir hata oluştu.');
    }

    switch (error.type) {
      case DioExceptionType.connectionError:
        return ApiError._(ApiErrorKind.offline, 'Sunucuya ulaşılamadı',
            'İnternet bağlantını ve API\'nin çalıştığını kontrol et.\n(${ApiConfig.baseUrl})');
      case DioExceptionType.connectionTimeout:
      case DioExceptionType.receiveTimeout:
      case DioExceptionType.sendTimeout:
        return ApiError._(ApiErrorKind.timeout, 'Sunucu yanıt vermedi',
            'İstek zaman aşımına uğradı. Biraz sonra tekrar dene.');
      default:
        break;
    }

    final status = error.response?.statusCode;
    final data = error.response?.data;
    final map = data is Map ? data : const {};

    // 1) Doğrulama hataları: alan alan mesajlar
    String? text;
    if (map['errors'] is Map) {
      text = (map['errors'] as Map)
          .values
          .expand((value) => value is List ? value : [value])
          .map((value) => value.toString())
          .toSet()
          .join('\n');
    }
    // 2) API'nin kendi mesajı ({ "message": "..." }) ya da ProblemDetails açıklaması
    text ??= map['message'] as String?;
    text ??= map['detail'] as String?;
    final apiTitle = map['title'] as String?;

    switch (status) {
      case 400:
        return ApiError._(ApiErrorKind.validation, apiTitle ?? 'Bilgilerde hata var',
            text ?? 'Gönderilen bilgileri kontrol et.');
      case 401:
        return ApiError._(ApiErrorKind.unauthorized, 'Oturum gerekli',
            text ?? 'Oturumun sona erdi, lütfen tekrar giriş yap.');
      case 403:
        return ApiError._(ApiErrorKind.forbidden, 'Yetkin yok', text ?? 'Bu işlem için yetkin yok.');
      case 404:
        return ApiError._(ApiErrorKind.notFound, 'Bulunamadı',
            text ?? 'Aradığın kayıt silinmiş ya da artık erişimin yok.');
      case 409:
        return ApiError._(ApiErrorKind.validation, apiTitle ?? 'Kayıt yapılamadı',
            text ?? 'İstek mevcut verilerle çakışıyor.');
    }
    if (status != null && status >= 500) {
      return ApiError._(ApiErrorKind.server, apiTitle ?? 'Sunucu hatası',
          text ?? 'Sunucuda bir hata oluştu. Biraz sonra tekrar dene.');
    }
    return ApiError._(ApiErrorKind.unknown, apiTitle ?? 'Bir şeyler ters gitti',
        text ?? 'Sunucu hatası: ${status ?? error.message}');
  }
}
