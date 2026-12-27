// 9. hafta son testleri: API'ye bağlanmadan çalışan birim testleri.
// Çalıştırma: cd mobile && flutter test
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:ortakrota_mobile/models/checklist.dart';
import 'package:ortakrota_mobile/models/expense.dart';
import 'package:ortakrota_mobile/models/profile.dart';
import 'package:ortakrota_mobile/utils/api_error.dart';
import 'package:ortakrota_mobile/utils/responsive.dart';
import 'package:ortakrota_mobile/utils/validators.dart';

/// Belirli bir durum kodu ve gövdeyle API hatası üretir
DioException _apiError(int status, Object? body) {
  final options = RequestOptions(path: '/api/test');
  return DioException(
    requestOptions: options,
    type: DioExceptionType.badResponse,
    response: Response(requestOptions: options, statusCode: status, data: body),
  );
}

void main() {
  group('ApiError: API hatalarını Türkçe mesaja çevirir', () {
    test('Bağlantı hatası "Sunucuya ulaşılamadı" olur', () {
      final error = ApiError.from(DioException(
        requestOptions: RequestOptions(path: '/api/trips'),
        type: DioExceptionType.connectionError,
      ));
      expect(error.kind, ApiErrorKind.offline);
      expect(error.title, 'Sunucuya ulaşılamadı');
    });

    test('Zaman aşımı ayrı türdür', () {
      final error = ApiError.from(DioException(
        requestOptions: RequestOptions(path: '/api/trips'),
        type: DioExceptionType.receiveTimeout,
      ));
      expect(error.kind, ApiErrorKind.timeout);
    });

    test('Doğrulama hataları alan alan birleştirilir', () {
      final error = ApiError.from(_apiError(400, {
        'title': 'Gönderilen bilgilerde hata var.',
        'errors': {
          'Name': ['Gezi adı zorunludur.'],
          'EndDate': ['Bitiş tarihi başlangıç tarihinden önce olamaz.'],
        },
      }));
      expect(error.kind, ApiErrorKind.validation);
      expect(error.message, contains('Gezi adı zorunludur.'));
      expect(error.message, contains('Bitiş tarihi'));
    });

    test('API\'nin kendi mesajı ({ message }) gösterilir', () {
      final error = ApiError.from(_apiError(404, {'message': '9 numaralı gezi bulunamadı.'}));
      expect(error.kind, ApiErrorKind.notFound);
      expect(error.message, '9 numaralı gezi bulunamadı.');
    });

    test('ProblemDetails açıklaması (detail) gösterilir', () {
      final error = ApiError.from(_apiError(403, {
        'title': 'Bu işlem için yetkiniz yok.',
        'detail': 'Bu işlem için gezideki rolünüz ya da site rolünüz yeterli değil.',
      }));
      expect(error.kind, ApiErrorKind.forbidden);
      expect(error.message, contains('rolünüz'));
    });

    test('Gövdesiz 401 ve 500 için varsayılan Türkçe mesaj kullanılır', () {
      expect(ApiError.from(_apiError(401, null)).kind, ApiErrorKind.unauthorized);
      final server = ApiError.from(_apiError(500, ''));
      expect(server.kind, ApiErrorKind.server);
      expect(server.message, isNotEmpty);
    });

    test('Dio dışı hatalar da güvenle karşılanır', () {
      expect(ApiError.from(Exception('x')).kind, ApiErrorKind.unknown);
    });
  });

  group('Responsive: ekran genişliğine göre düzen', () {
    test('Telefon, küçük tablet ve geniş ekran sınıfları', () {
      expect(Responsive.sizeOf(390), ScreenSize.compact);
      expect(Responsive.sizeOf(700), ScreenSize.medium);
      expect(Responsive.sizeOf(1024), ScreenSize.expanded);
    });

    test('Gezi listesi 1 / 2 / 3 sütun', () {
      expect(Responsive.columnsFor(390), 1);
      expect(Responsive.columnsFor(820), 2);
      expect(Responsive.columnsFor(1180), 3);
    });
  });

  group('Harcama ve liste doğrulamaları', () {
    test('Tutar virgüllü ya da noktalı yazılabilir, en fazla 2 ondalık', () {
      expect(Validators.parseAmount('1500'), 1500);
      expect(Validators.parseAmount('1500,50'), 1500.5);
      expect(Validators.parseAmount('12.345'), isNull);
      expect(Validators.expenseAmount(''), 'Tutar zorunludur.');
      expect(Validators.expenseAmount('0'), 'Tutar 0,01 ile 1.000.000 arasında olmalıdır.');
      expect(Validators.expenseAmount('99,90'), isNull);
    });

    test('Liste maddesi 2-150 karakter', () {
      expect(Validators.checklistText(' '), 'Madde metni zorunludur.');
      expect(Validators.checklistText('a'), 'Madde 2-150 karakter arasında olmalıdır.');
      expect(Validators.checklistText('Pasaport'), isNull);
    });

    test('Harcama isteği API\'nin beklediği JSON\'a dönüşür', () {
      final equal = ExpenseInput(
        description: 'Otel',
        amount: 1500,
        date: DateTime(2026, 11, 20),
        paidById: 'u1',
        participantIds: const ['u1', 'u2'],
      ).toJson();
      expect(equal['date'], '2026-11-20');
      expect(equal['participantIds'], ['u1', 'u2']);
      expect(equal.containsKey('shares'), isFalse);

      final custom = ExpenseInput(
        description: 'Yemek',
        amount: 300,
        date: DateTime(2026, 11, 21),
        paidById: 'u1',
        shares: const {'u1': 100, 'u2': 200},
      ).toJson();
      expect(custom['shares'], [
        {'userId': 'u1', 'amount': 100},
        {'userId': 'u2', 'amount': 200},
      ]);
    });

    test('Kuruş farkı olan paylar eşit bölüşüm sayılır', () {
      Expense withShares(List<double> amounts) => Expense.fromJson({
            'id': 1,
            'tripId': 3,
            'description': 'Test',
            'amount': amounts.fold<double>(0, (a, b) => a + b),
            'date': '2026-11-20',
            'paidById': 'u1',
            'paidByName': 'Demo',
            'canEdit': true,
            'shares': [
              for (var i = 0; i < amounts.length; i++)
                {'userId': 'u$i', 'fullName': 'Kişi $i', 'shareAmount': amounts[i]},
            ],
          });
      expect(withShares([33.34, 33.33, 33.33]).isEqualSplit, isTrue);
      expect(withShares([100, 200]).isEqualSplit, isFalse);
    });
  });

  group('JSON modelleri', () {
    test('Liste ve işaretleyen kişi okunur', () {
      final checklist = Checklist.fromJson({
        'tripId': 3,
        'totalCount': 2,
        'doneCount': 1,
        'canEdit': true,
        'items': [
          {'id': 2, 'tripId': 3, 'text': 'Şarj aleti', 'isDone': false},
          {
            'id': 1,
            'tripId': 3,
            'text': 'Pasaport',
            'isDone': true,
            'checkedById': 'u1',
            'checkedByName': 'Demo Kullanıcı',
          },
        ],
      });
      expect(checklist.items.length, 2);
      expect(checklist.items.last.checkedByName, 'Demo Kullanıcı');
      expect(checklist.items.first.checkedByName, isNull);
    });

    test('Profil sayıları ve rolü okunur', () {
      final profile = Profile.fromJson({
        'id': 'u1',
        'fullName': 'Demo Kullanıcı',
        'email': 'demo@ortakrota.com',
        'roles': ['User'],
        'createdAt': '2026-12-06T10:00:00Z',
        'tripCount': 3,
        'ownedTripCount': 3,
        'placeCount': 8,
        'paidExpenseCount': 5,
        'totalPaid': 3400.00,
      });
      expect(profile.isAdmin, isFalse);
      expect(profile.totalPaid, 3400);
      expect(profile.placeCount, 8);
    });
  });
}
