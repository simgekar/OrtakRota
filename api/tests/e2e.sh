#!/usr/bin/env bash
# OrtakRota API uçtan uca (end-to-end) testi
# Gerçek bir senaryoyu baştan sona çalıştırır: kayıt, giriş, gezi, davet, mekan ve oy, günlük plan,
# harcama ve borç özeti, kontrol listesi, profil, yönetim paneli ve hata yanıtları.
# Her adımda HTTP durum kodunu (ve gerekiyorsa yanıttaki değeri) kontrol eder.
#
# Kullanım (API çalışırken):   bash api/tests/e2e.sh
# Başka adres için:            API=http://localhost:5180 bash api/tests/e2e.sh
# Gerekenler: bash, curl (macOS, Linux ve Windows'ta Git Bash'te vardır)

API="${API:-http://localhost:5180}"
RUN="$(date +%s)"                     # her çalıştırmada benzersiz e-postalar
PASS=0; FAIL=0
J='Content-Type: application/json'

green() { printf '\033[32m%s\033[0m\n' "$1"; }
red()   { printf '\033[31m%s\033[0m\n' "$1"; }

# req YÖNTEM YOL [TOKEN] [GÖVDE]  ->  $CODE ve $BODY
req() {
  local method="$1" path="$2" token="$3" body="$4" out
  local args=(-s -X "$method" "$API$path" -H "$J" -w $'\n%{http_code}')
  [ -n "$token" ] && args+=(-H "Authorization: Bearer $token")
  [ -n "$body" ] && args+=(-d "$body")
  out="$(curl "${args[@]}")"
  CODE="${out##*$'\n'}"
  BODY="${out%$'\n'*}"
}

# check "açıklama" BEKLENEN_KOD [yanıtta geçmesi gereken metin]
check() {
  local name="$1" expected="$2" contains="$3"
  if [ "$CODE" = "$expected" ] && { [ -z "$contains" ] || [[ "$BODY" == *"$contains"* ]]; }; then
    PASS=$((PASS + 1)); green "  GEÇTİ  $name ($CODE)"
  else
    FAIL=$((FAIL + 1)); red "  KALDI  $name (beklenen $expected${contains:+ ve \"$contains\"}, gelen $CODE)"
    echo "         yanıt: ${BODY:0:300}"
  fi
}

# get ALAN  ->  yanıttaki ilk "ALAN": değeri (tırnaksız)
get() { printf '%s' "$BODY" | grep -o "\"$1\":\"\{0,1\}[^\",}]*" | head -1 | sed -E "s/\"$1\":\"?//"; }

echo "OrtakRota API uçtan uca testi -> $API"

# API ayakta mı?
if ! curl -s -o /dev/null "$API/openapi/v1.json"; then
  red "API'ye ulaşılamadı. Önce API'yi başlatın (dotnet run)."; exit 1
fi

echo "1) Hesaplar"
req POST /api/auth/register "" "{\"fullName\":\"Test Kurucu\",\"email\":\"kurucu$RUN@test.com\",\"password\":\"Test123\"}"
check "Kurucu kaydı" 200 '"token"'
OWNER="$(get token)"; OWNER_ID="$(get id)"
req POST /api/auth/register "" "{\"fullName\":\"Test Üye\",\"email\":\"uye$RUN@test.com\",\"password\":\"Test123\"}"
check "Üye kaydı" 200 '"token"'
MEMBER="$(get token)"; MEMBER_ID="$(get id)"
req POST /api/auth/register "" "{\"fullName\":\"Test Kurucu\",\"email\":\"kurucu$RUN@test.com\",\"password\":\"Test123\"}"
check "Aynı e-postayla ikinci kayıt reddedilir" 400 "zaten var"
req POST /api/auth/login "" "{\"email\":\"kurucu$RUN@test.com\",\"password\":\"yanlis\"}"
check "Yanlış şifreyle giriş" 401

echo "2) Gezi ve davet"
req POST /api/trips "$OWNER" '{"name":"E2E Test Gezisi","description":"Otomatik test","startDate":"2027-05-01","endDate":"2027-05-03"}'
check "Gezi oluşturma" 201 '"inviteCode"'
TRIP="$(get id)"; CODE_INV="$(get inviteCode)"
req GET "/api/trips/$TRIP" "$MEMBER"
check "Üye olmayan geziyi göremez" 404
req POST /api/trips/join "$MEMBER" "{\"inviteCode\":\"$CODE_INV\"}"
check "Davet koduyla katılma" 200
req GET "/api/trips/$TRIP/members" "$OWNER"
check "Üye listesinde iki kişi" 200 "uye$RUN@test.com"

echo "3) Mekan ve oy"
req POST "/api/trips/$TRIP/places" "$OWNER" '{"name":"Peri Bacaları","category":"Sight","latitude":38.66,"longitude":34.85}'
check "Mekan ekleme" 201
PLACE="$(get id)"
req PUT "/api/places/$PLACE/vote" "$MEMBER" '{"value":1}'
check "Oy verme" 200
req GET "/api/trips/$TRIP/places" "$OWNER"
check "Fikir havuzunda oy puanı" 200 '"score":1'

echo "4) Günlük plan"
req POST "/api/trips/$TRIP/itinerary" "$OWNER" "{\"placeId\":$PLACE,\"dayNumber\":1}"
check "Mekanı 1. güne ekleme" 201
req GET "/api/trips/$TRIP/itinerary" "$MEMBER"
check "Plan 3 gün olarak gelir" 200 '"dayNumber":3'

echo "5) Harcama ve borç özeti"
req POST "/api/trips/$TRIP/expenses" "$OWNER" '{"description":"Otel","amount":1000,"date":"2027-05-01"}'
check "Eşit bölüşümlü harcama" 201 '"shareAmount":500'
req POST "/api/trips/$TRIP/expenses" "$OWNER" '{"description":"Hatalı","amount":100,"date":"2027-05-01","shares":[{"userId":"'"$OWNER_ID"'","amount":30}]}'
check "Payları tutmayan harcama reddedilir" 400 "toplam"
req GET "/api/trips/$TRIP/expenses/summary" "$MEMBER"
check "Borç özeti: üye kurucuya 500 borçlu" 200 '"amount":500'

echo "6) Yanımıza Alınacaklar"
req POST "/api/trips/$TRIP/checklist" "$MEMBER" '{"text":"Pasaport"}'
check "Madde ekleme" 201
ITEM="$(get id)"
req POST "/api/trips/$TRIP/checklist" "$OWNER" '{"text":"pasaport"}'
check "Aynı madde reddedilir" 400 "zaten var"
req PUT "/api/checklist/$ITEM/done" "$OWNER" '{"isDone":true}'
check "Madde işaretleme" 200 "\"isDone\":true"

echo "7) Profil"
req GET /api/profile "$OWNER"
check "Profil sayıları" 200 '"ownedTripCount":1'
req PUT /api/profile "$OWNER" '{"fullName":"Test Kurucu Yeni"}'
check "Ad güncelleme" 200 "Yeni"
req PUT /api/profile/password "$OWNER" '{"currentPassword":"yanlis","newPassword":"Yeni123","confirmPassword":"Yeni123"}'
check "Yanlış mevcut şifre reddedilir" 400 "Mevcut"
req PUT /api/profile/password "$OWNER" '{"currentPassword":"Test123","newPassword":"Yeni123","confirmPassword":"Yeni123"}'
check "Şifre değiştirme" 204
req POST /api/auth/login "" "{\"email\":\"kurucu$RUN@test.com\",\"password\":\"Yeni123\"}"
check "Yeni şifreyle giriş" 200

echo "8) Yetki ve hata yanıtları"
req GET /api/trips ""
check "Token olmadan 401 (Türkçe ProblemDetails)" 401 "Oturum"
req GET /api/admin/stats "$OWNER"
check "Normal kullanıcı yönetim paneline giremez" 403 "yetkiniz yok"
req GET /api/trips/999999 "$OWNER"
check "Olmayan gezi 404" 404
req GET /api/olmayan-adres "$OWNER"
check "Olmayan adres 404 (ProblemDetails)" 404 "bulunamad"
req POST /api/trips "$OWNER" '{"name":"","startDate":"2027-05-03","endDate":"2027-05-01"}'
check "Geçersiz gezi formu 400 (alan alan hata)" 400 '"errors"'

echo "9) Yönetim paneli ve temizlik"
req POST /api/auth/login "" '{"email":"admin@ortakrota.com","password":"Admin123"}'
ADMIN="$(get token)"
req GET /api/admin/stats "$ADMIN"
check "Admin özet sayıları" 200 '"userCount"'
req PUT "/api/users/$MEMBER_ID/lock" "$ADMIN" '{"isLocked":true}'
check "Üyeyi askıya alma" 204
req GET /api/trips "$MEMBER"
check "Askıdaki üyenin eski token'ı geçersiz" 401
req DELETE "/api/admin/trips/$TRIP" "$ADMIN"
check "Test gezisini silme" 204

echo
TOTAL=$((PASS + FAIL))
if [ "$FAIL" -eq 0 ]; then
  green "Sonuç: $TOTAL testin hepsi geçti."
else
  red "Sonuç: $TOTAL testten $FAIL tanesi kaldı."
fi
exit "$FAIL"
