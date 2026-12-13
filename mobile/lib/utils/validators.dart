/// Formlarda kullanılan doğrulama kuralları (API'deki kurallarla aynı).
class Validators {
  static final _emailRegex = RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$');

  static String? email(String? value) {
    if (value == null || value.trim().isEmpty) return 'E-posta zorunludur.';
    if (!_emailRegex.hasMatch(value.trim())) return 'Geçerli bir e-posta adresi girin.';
    return null;
  }

  static String? loginPassword(String? value) {
    if (value == null || value.isEmpty) return 'Şifre zorunludur.';
    return null;
  }

  static String? fullName(String? value) {
    if (value == null || value.trim().isEmpty) return 'Ad soyad zorunludur.';
    if (value.trim().length < 3) return 'Ad soyad en az 3 karakter olmalıdır.';
    return null;
  }

  /// Kayıtta şifre kuralı: en az 6 karakter, bir büyük harf, bir küçük harf, bir rakam.
  static String? newPassword(String? value) {
    if (value == null || value.isEmpty) return 'Şifre zorunludur.';
    if (value.length < 6) return 'Şifre en az 6 karakter olmalıdır.';
    if (!value.contains(RegExp(r'[A-Z]'))) return 'Şifre en az bir büyük harf içermelidir.';
    if (!value.contains(RegExp(r'[a-z]'))) return 'Şifre en az bir küçük harf içermelidir.';
    if (!value.contains(RegExp(r'[0-9]'))) return 'Şifre en az bir rakam içermelidir.';
    return null;
  }

  static String? tripName(String? value) {
    if (value == null || value.trim().isEmpty) return 'Gezi adı zorunludur.';
    final length = value.trim().length;
    if (length < 3 || length > 100) return 'Gezi adı 3-100 karakter arasında olmalıdır.';
    return null;
  }

  static String? tripDescription(String? value) {
    if (value != null && value.trim().length > 500) {
      return 'Açıklama en fazla 500 karakter olabilir.';
    }
    return null;
  }

  static String? inviteCode(String? value) {
    final code = value?.trim() ?? '';
    if (code.isEmpty) return 'Davet kodu zorunludur.';
    if (code.length != 6) return 'Davet kodu 6 karakterdir.';
    return null;
  }

  /// Bitiş tarihi başlangıç tarihinden önce olamaz
  static String? tripDates(DateTime? start, DateTime? end) {
    if (start == null) return 'Başlangıç tarihi zorunludur.';
    if (end == null) return 'Bitiş tarihi zorunludur.';
    if (end.isBefore(start)) return 'Bitiş tarihi başlangıç tarihinden önce olamaz.';
    return null;
  }

  static String? placeName(String? value) {
    if (value == null || value.trim().isEmpty) return 'Mekan adı zorunludur.';
    final length = value.trim().length;
    if (length < 2 || length > 150) return 'Mekan adı 2-150 karakter arasında olmalıdır.';
    return null;
  }

  static String? placeAddress(String? value) {
    if (value != null && value.trim().length > 250) {
      return 'Adres en fazla 250 karakter olabilir.';
    }
    return null;
  }

  static String? placeNote(String? value) {
    if (value != null && value.trim().length > 500) {
      return 'Not en fazla 500 karakter olabilir.';
    }
    return null;
  }

  static String? expenseDescription(String? value) {
    if (value == null || value.trim().isEmpty) return 'Açıklama zorunludur.';
    final length = value.trim().length;
    if (length < 2 || length > 150) return 'Açıklama 2-150 karakter arasında olmalıdır.';
    return null;
  }

  /// "1500", "1500,50" ya da "1500.50" biçimindeki tutarı sayıya çevirir; geçersizse null.
  static double? parseAmount(String? value) {
    final text = (value ?? '').trim().replaceAll(' ', '').replaceAll(',', '.');
    if (text.isEmpty) return null;
    if (!RegExp(r'^\d+(\.\d{1,2})?$').hasMatch(text)) return null;
    return double.tryParse(text);
  }

  static String? expenseAmount(String? value) {
    if (value == null || value.trim().isEmpty) return 'Tutar zorunludur.';
    final amount = parseAmount(value);
    if (amount == null) return 'Geçerli bir tutar girin (en fazla 2 ondalık).';
    if (amount < 0.01 || amount > 1000000) return 'Tutar 0,01 ile 1.000.000 arasında olmalıdır.';
    return null;
  }

  /// Kişi kişi bölüşümde bir üyenin payı (boş bırakılırsa 0 sayılır)
  static String? shareAmount(String? value) {
    if (value == null || value.trim().isEmpty) return null;
    final amount = parseAmount(value);
    if (amount == null) return 'Geçersiz tutar';
    if (amount > 1000000) return 'Çok büyük';
    return null;
  }

  static String? checklistText(String? value) {
    if (value == null || value.trim().isEmpty) return 'Madde metni zorunludur.';
    final length = value.trim().length;
    if (length < 2 || length > 150) return 'Madde 2-150 karakter arasında olmalıdır.';
    return null;
  }
}
