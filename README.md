# OrtakRota – Arkadaşlarla Ortak Seyahat Planlayıcı
2026–2027 Güz Dönemi

> **Haftalık videolar ve belgeler (Google Drive)**
> - **Web – BLM4581 Ağ Tabanlı Teknolojiler:** [OrtakRota (Web) Drive klasörü](https://drive.google.com/drive/folders/1DoQ8NhSyS5AhAVvxNIhvCh4xN5CHPGEH?usp=sharing)
> - **Mobil – BLM4587 Flutter:** [OrtakRota Mobil Drive klasörü](https://drive.google.com/drive/folders/1Q3tAxEcVzw6KZS9-mEvfkRNg-UiJF0sf?usp=sharing)

Bir grup arkadaşın aynı gezi planı üzerinde birlikte ve eş zamanlı çalışmasını sağlayan web portalı.
Depoda iki dersin dönem projesi birlikte bulunur:

- **BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları:** ASP.NET Core MVC web portalı (`OrtakRota.Web/`)
- **BLM4587 iOS ile Mobil Uygulama Geliştirme I (Flutter):** ASP.NET Core Web API (`api/`) ve Flutter mobil uygulama (`mobile/`)

Üç parça da aynı PostgreSQL veritabanını ve aynı varlık sınıflarını kullanır.

**Grup üyeleri:** Simge Karsavuranoğlu ([@simgekar](https://github.com/simgekar)), Rana Berkdemir ([@Ranaberkdemir](https://github.com/Ranaberkdemir))

## Kullanılan teknolojiler

- ASP.NET Core MVC (.NET 10)
- Entity Framework Core 10 + PostgreSQL (Npgsql), Code-First migration
- ASP.NET Core Identity (kullanıcı ve roller)
- Bootstrap 5, Bootstrap Icons, jQuery
- Web API + Swagger (Microsoft.AspNetCore.OpenApi, Swashbuckle Swagger UI)
- Leaflet + OpenStreetMap harita, Nominatim mekan arama
- ASP.NET Core SignalR (WebSocket) ile anlık güncelleme
- SortableJS ile sürükle-bırak günlük plan
- Hesap makinesi tuş takımı ve kuruş hassasiyetinde harcama bölüşümü (saf JavaScript ve C#)
- xUnit ile birim testleri

## Proje yapısı

```
OrtakRota/
├── OrtakRota.sln
├── api/
│   └── OrtakRota.Api/   Flutter uygulamasının kullandığı Web API (Swagger ile test edilir)
├── mobile/              Flutter (Dart) mobil uygulama
├── tests/
│   └── OrtakRota.Web.Tests/  xUnit birim testleri (harcama bölüşümü, hesaplaşma, içerik denetimi)
└── OrtakRota.Web/
    ├── Controllers/     MVC controller'ları
    ├── Data/            AppDbContext (EF Core)
    ├── Models/          Varlık sınıfları (Trip, TripMember, Place, Vote, ...)
    ├── Migrations/      EF Core migration dosyaları
    ├── Views/           Razor görünümleri
    └── wwwroot/         CSS, JS ve diğer statik dosyalar
```

## Veritabanı tabloları

| Tablo | İçerik |
|---|---|
| AspNetUsers (AppUser) | Kullanıcılar |
| AspNetRoles | Site rolleri (Admin, User) |
| Trips | Geziler (ad, tarih, davet kodu, kurucu) |
| TripMembers | Gezi üyelikleri ve gezi içi rol (Owner / Editor / Viewer) |
| Places | Fikir havuzundaki mekanlar (konum, kategori) |
| Votes | Mekanlara verilen +1 / –1 oylar |
| ItineraryItems | Günlük plan kartları (gün, sıra, saat) |
| Expenses | Harcamalar |
| ExpenseShares | Harcamanın kişilere düşen payları |
| ChecklistItems | Ortak “Yanımıza Alınacaklar” listesi |

## Kurulum ve çalıştırma

### 1. Gerekenler

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (kontrol: `dotnet --list-sdks`)
- [PostgreSQL](https://www.postgresql.org/download/) (kurulumda `postgres` kullanıcısı için bir şifre belirleyin)
- VS Code (C# Dev Kit eklentisiyle) veya Visual Studio 2026

### 2. Veritabanını oluşturun

pgAdmin'de ya da `psql` ile boş bir veritabanı açın:

```sql
CREATE DATABASE ortakrota;
```

### 3. Bağlantı dizesini User Secrets'a yazın

Veritabanı şifresi **depoya konmaz**. Her geliştirici kendi bilgisayarında User Secrets kullanır.
Proje klasöründe (`OrtakRota.Web`) şu komutu çalıştırın; `SIFRENIZ` yerine kendi PostgreSQL şifrenizi yazın:

```bash
cd OrtakRota.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=ortakrota;Username=postgres;Password=SIFRENIZ"
```

Visual Studio kullanıyorsanız: projeye sağ tıklayın → **Manage User Secrets** → açılan `secrets.json` dosyasına yazın:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=ortakrota;Username=postgres;Password=SIFRENIZ"
  }
}
```

### 4. Migration'ları uygulayın

EF Core komut satırı aracını bir kez kurun:

```bash
dotnet tool install --global dotnet-ef --version 10.0.0
```

Ardından tabloları oluşturun:

```bash
cd OrtakRota.Web
dotnet ef database update
```

Modellerde değişiklik yaptığınızda yeni migration ekleyip veritabanını güncelleyin:

```bash
dotnet ef migrations add DegisiklikAdi
dotnet ef database update
```

### 5. Uygulamayı çalıştırın

```bash
cd OrtakRota.Web
dotnet run
```

Tarayıcıda `http://localhost:5080` adresini açın. Visual Studio'da `OrtakRota.sln` dosyasını açıp **F5** ile de çalıştırabilirsiniz.

### 6. Kullanıcı girişi ve roller

İlk çalıştırmada `Admin` ve `User` rolleri ile iki hazır hesap otomatik oluşturulur (web ve API aynı hesapları kullanır):

| Hesap | Şifre | Rol |
|---|---|---|
| `admin@ortakrota.com` | `Admin123` | Admin |
| `demo@ortakrota.com` | `Demo123` | User |

**Kayıt Ol** sayfasından açılan her yeni hesap `User` rolüyle başlar. Şifre en az 6 karakter olmalı ve en az bir büyük harf, bir küçük harf ve bir rakam içermelidir.

Gezi içinde ayrıca üç yetki vardır: geziyi kuran **Kurucu (Owner)**, davet koduyla katılan **Düzenleyici (Editor)** ve kurucunun yetkisini düşürdüğü **İzleyici (Viewer)**.

### 7. Web API ve Swagger

Web projesinin kendi REST API'si vardır; Fikir Havuzu sayfasındaki harita da mekanları bu API ile okur ve yazar.
Uygulama çalışırken Swagger arayüzü: `http://localhost:5080/swagger`

API, sitenin oturum çerezini kullanır. Swagger'da denemek için önce aynı tarayıcıda siteye giriş yapın, sonra `/swagger` sayfasını açın. Giriş yapılmadan çağrılan uç noktalar `401`, yetkisi olmayan işlemler `403` döner.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/trips` | Giriş yapmış | Üyesi olunan geziler (Admin: tümü) |
| GET | `/api/trips/{id}` | Gezi üyesi | Gezi bilgisi |
| POST | `/api/trips` | Giriş yapmış | Yeni gezi, ekleyen kişi Kurucu olur |
| PUT | `/api/trips/{id}` | Kurucu / Düzenleyici | Geziyi günceller |
| DELETE | `/api/trips/{id}` | Kurucu | Geziyi siler |
| GET | `/api/trips/{tripId}/places` | Gezi üyesi | Gezinin mekanları (puana göre sıralı) |
| GET | `/api/places/{id}` | Gezi üyesi | Mekan bilgisi |
| POST | `/api/trips/{tripId}/places` | Kurucu / Düzenleyici | Geziye mekan ekler |
| PUT | `/api/places/{id}` | Kurucu / Düzenleyici | Mekanı günceller |
| DELETE | `/api/places/{id}` | Kurucu / Düzenleyici | Mekanı siler |

Örnek mekan gövdesi (`POST /api/trips/1/places`):

```json
{
  "name": "Galata Kulesi",
  "category": "Sight",
  "latitude": 41.025631,
  "longitude": 28.974167,
  "address": "Bereketzade, Galata Kulesi, Beyoğlu, İstanbul",
  "note": "Gün batımında gidelim"
}
```

Kategoriler: `Sight` (Gezilecek Yer), `Food` (Restoran / Kafe), `Museum` (Müze), `Accommodation` (Konaklama), `Shopping` (Alışveriş), `Other` (Diğer).

### 8. Oylama

Fikir Havuzu sayfasında her mekanın altında **kalp (+1)** ve **beğenmeme (–1)** butonları vardır. Gezinin tüm üyeleri (İzleyici dahil) oy verebilir; her kullanıcının bir mekana tek oyu olur. Aynı butona tekrar basmak oyu geri alır, diğer butona basmak oyu değiştirir. Mekanlar toplam puana göre sıralanır, en yüksek puanlı mekan "En popüler" etiketi alır.

| Metot | Uç nokta | Açıklama |
|---|---|---|
| GET | `/api/trips/{tripId}/votes/mine` | Giriş yapan kullanıcının bu gezideki oyları |
| PUT | `/api/places/{id}/vote` | Oy ver veya değiştir, gövde: `{ "value": 1 }` ya da `{ "value": -1 }` |
| DELETE | `/api/places/{id}/vote` | Oyu geri al |

### 9. Anlık güncelleme (SignalR)

Fikir Havuzu sayfası açıldığında tarayıcı `/hubs/trip` adresindeki SignalR merkezine (TripHub) bağlanır ve o gezinin grubuna katılır. Bir üye mekan eklediğinde, düzenlediğinde, sildiğinde ya da oy verdiğinde, aynı geziye bakan herkesin haritası, listesi ve puanları sayfa yenilenmeden güncellenir; başkasının yaptığı değişiklik sağ altta kısa bir bildirimle gösterilir.

Sayfanın sağ üstündeki gösterge bağlantı durumunu gösterir: **Canlı**, **Yeniden bağlanıyor…** veya **Çevrimdışı**. Bağlantı koparsa istemci kendiliğinden yeniden bağlanır, yeniden bağlanınca mekanları baştan yükler.

Denemek için aynı geziyi iki farklı tarayıcıda (ya da biri gizli pencere) iki farklı hesapla açın ve birinde mekan ekleyin veya oy verin.

### 10. Günlük plan

Gezinin detay sayfasındaki **Planı Aç** butonu (`/Trips/{id}/Plan`) gezinin her günü için bir kart açar. Sağdaki Fikir Havuzu'ndan mekanlar sürüklenip istenen güne bırakılır; kartlar gün içinde sürüklenerek sıralanır ya da başka bir güne taşınır. Her karta saat ve not eklenebilir. Bir günün başlığına tıklayınca o günün durakları haritada numaralı işaretler ve çizgiyle gösterilir. Plandaki değişiklikler SignalR ile aynı gezideki diğer üyelere anında yansır. İzleyici planı görür ama değiştiremez.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/trips/{tripId}/itinerary` | Gezi üyesi | Plan kartları (gün ve sıraya göre) |
| POST | `/api/trips/{tripId}/itinerary` | Kurucu / Düzenleyici | Mekanı bir günün sonuna ekler: `{ "placeId": 3, "dayNumber": 1 }` |
| PUT | `/api/trips/{tripId}/itinerary/order` | Kurucu / Düzenleyici | Sürükle-bırak sonrası günleri ve sıraları kaydeder: `{ "days": [ { "dayNumber": 1, "itemIds": [5, 2, 7] } ] }` |
| PUT | `/api/itinerary/{id}` | Kurucu / Düzenleyici | Saat ve not: `{ "startTime": "14:30", "note": "Bilet al" }` |
| DELETE | `/api/itinerary/{id}` | Kurucu / Düzenleyici | Kartı plandan çıkarır (mekan fikir havuzunda kalır) |

### 11. Bütçe ve harcama bölüşümü

Gezinin detay sayfasındaki **Bütçeyi Aç** butonu (`/Trips/{id}/Butce`) gezinin ortak harcamalarını açar. Üstte toplam harcama, kişi başı ortalama ve giriş yapan kullanıcının alacaklı mı borçlu mu olduğu görünür.

- **Harcama Ekle:** tutar, sayfadaki **hesap makinesi tuş takımıyla** girilir (klavyeden de yazılabilir). `3×250` ya da `420+185,50` gibi işlemler doğrudan yazılabilir; işlem `eval` kullanılmadan, çarpma ve bölme önce yapılacak şekilde hesaplanır.
- **Bölüşüm:** *Eşit böl* seçilirse tutar işaretlenen kişiler arasında kuruşuna kadar bölünür (100 ₺ / 3 = 33,34 + 33,33 + 33,33). *Kişi kişi* seçilirse herkesin payı ayrı girilir; form, dağıtılmayan ya da fazla girilen tutarı anında gösterir.
- **Kim ne ödedi?** tablosunda her üyenin ödediği, kendisine düşen pay ve bakiyesi (yeşil: alacaklı, kırmızı: borçlu) görünür.
- **Hesaplaşma:** herkesin hesabını kapatmak için gereken ödemeler (algoritma için bkz. *13. Birim testleri*).

Harcamayı Kurucu ve Düzenleyici ekler. Düzenleyici yalnızca kendi ödediği harcamayı, Kurucu ise tüm harcamaları düzenleyip silebilir. Değişiklikler SignalR ile aynı gezideki diğer üyelere anında yansır.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/trips/{tripId}/expenses` | Gezi üyesi | Harcamalar, kişilere düşen paylarıyla (en yeni tarih en üstte) |
| GET | `/api/expenses/{id}` | Gezi üyesi | Harcama detayı |
| POST | `/api/trips/{tripId}/expenses` | Kurucu / Düzenleyici | Eşit bölüşüm: `{ "description": "Akşam yemeği", "amount": 900, "date": "2026-12-06", "splitMode": "equal", "participantIds": ["…", "…"] }` · Kişi kişi: `"splitMode": "custom", "shares": [ { "userId": "…", "amount": 600 } ]` |
| PUT | `/api/expenses/{id}` | Ödeyen Düzenleyici / Kurucu | Harcamayı ve paylarını günceller |
| DELETE | `/api/expenses/{id}` | Ödeyen Düzenleyici / Kurucu | Harcamayı siler |
| GET | `/api/trips/{tripId}/expenses/summary` | Gezi üyesi | Toplam; kişi başı ödenen, düşen pay ve bakiye; hesaplaşma listesi |

### 12. Yanımıza Alınacaklar

Gezinin detay sayfasındaki **Listeyi Aç** butonu (`/Trips/{id}/Liste`) gezinin ortak kontrol listesini açar. Üstteki ilerleme çubuğu kaç maddenin hazır olduğunu gösterir.

- Madde, üstteki kutuya yazılarak ya da **öneriler** (Pasaport / kimlik, Şarj aleti, Powerbank…) tıklanarak eklenir. Aynı madde (büyük/küçük harf farkı gözetmeden) ikinci kez eklenemez.
- Kutucuk işaretlenince madde **Hazır olanlar** bölümüne geçer ve altında kimin hazırladığı yazar.
- Madde metnine **çift tıklayınca** yerinde düzenlenir (Enter kaydeder, Esc vazgeçer). **Hazır olanları temizle** tamamlanan maddeleri topluca kaldırır.
- Bir üyenin yaptığı her değişiklik SignalR ile diğer üyelerin ekranına anında yansır; değişen madde kısa süre renkli vurgulanır ve sağ altta bildirim çıkar.

Listeyi gezinin tüm üyeleri görür; ekleme, işaretleme, düzenleme ve silme Kurucu ve Düzenleyiciye açıktır.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/trips/{tripId}/checklist` | Gezi üyesi | Liste: toplam ve hazır madde sayısı, maddeler (önce yapılmamışlar) |
| POST | `/api/trips/{tripId}/checklist` | Kurucu / Düzenleyici | Madde ekler: `{ "text": "Pasaport" }` |
| PUT | `/api/checklist/{id}` | Kurucu / Düzenleyici | Madde metnini günceller |
| PUT | `/api/checklist/{id}/done` | Kurucu / Düzenleyici | İşaretler ya da işareti kaldırır: `{ "isDone": true }` (işaretleyen kişi kaydedilir) |
| DELETE | `/api/checklist/{id}` | Kurucu / Düzenleyici | Maddeyi siler |
| DELETE | `/api/trips/{tripId}/checklist/done` | Kurucu / Düzenleyici | Hazır olan maddeleri topluca siler |

### 13. Birim testleri (xUnit)

Hesaplaşma algoritması `OrtakRota.Web/Services/ExpenseCalculator.cs` içindedir ve veritabanından bağımsızdır:

1. Borcu bir alacaklının alacağına **birebir eşit** olan kişi doğrudan ona öder (tek ödemeyle iki kişinin hesabı kapanır).
2. Kalanlarda her adımda **en çok borçlu olan, en çok alacaklı olana** öder. Her ödeme en az bir kişinin hesabını sıfırladığı için *n* kişide en fazla *n − 1* ödeme yapılır.

Testler `tests/OrtakRota.Web.Tests` projesindedir:

- **ExpenseCalculatorTests:** eşit bölüşümde kuruşların dağıtılması, payların toplamının tutara eşitliği, iki kişilik ve kuruşluk hesaplaşma, birebir eşleşmelerin ödeme sayısını azaltması, aynı bakiyelerin hep aynı sonucu vermesi, toplamı sıfır olmayan bakiyelerde hata ve 500 rastgele senaryoda herkesin hesabının kapanması.
- **ContentModerationTests:** temiz metinlerin (tarih, saat, tutar, kısaltma, "Malatya" gibi kelimeler) işaretlenmemesi; bağlantı, telefon numarası, e-posta, uygunsuz kelime (Türkçe büyük harf dahil), tamamı büyük harf ve tekrarlanan karakterin yakalanması; birden fazla gerekçenin birlikte dönmesi.

Depo kökünde çalıştırmak için:

```bash
dotnet test tests/OrtakRota.Web.Tests
```

### 14. Yönetim paneli

`Admin` rolündeki kullanıcılar menüde **Yönetim** bağlantısını görür (`/Admin`). Diğer kullanıcılar bu sayfalara girmeye çalışırsa "Erişim engellendi" sayfasına yönlendirilir.

- **Özet:** kullanıcı, yönetici, kilitli hesap, gezi, şu an süren ve yaklaşan gezi sayıları; mekan, oy, plandaki durak, harcama sayısı ve toplam harcanan tutar, liste maddesi ve hazır olma yüzdesi; **son 14 günün etkinlik grafiği** (her gün eklenen kullanıcı, gezi, mekan ve harcama); **en hareketli 5 gezi**; son kayıt olan kullanıcılar ve son geziler. İncelenmeyi bekleyen içerik varsa en üstte uyarı çıkar.
- **Kullanıcılar:** arama, Admin rolü verme veya geri alma, hesabı kilitleme veya kilidi açma (kilitlenen kullanıcı giriş yapamaz, açık oturumu kapanır)
- **Geziler:** tüm gezileri listeleme, arama ve silme
- **Mekanlar:** gezi ve ada göre filtreleme, uygunsuz mekanları silme
- **İçerik Denetimi** (`/Admin/Moderation`): kullanıcıların yazdığı mekan adları ve notları, harcama açıklamaları ve liste maddeleri tek listede. Bağlantı, telefon numarası, e-posta adresi, uygunsuz kelime, tamamı büyük harf ya da art arda tekrarlanan karakter içerenler gerekçesiyle birlikte **şüpheli** olarak işaretlenir ve en üstte görünür. Türe göre süzme, "yalnızca şüpheliler" anahtarı ve arama vardır. Yönetici bir içeriği kaldırdığında gezideki üyelerin ekranından SignalR ile anında kalkar.

Denetim kuralları `OrtakRota.Web/Services/ContentModeration.cs` içindedir. Metni değiştirmez ya da engellemez; yalnızca yöneticiye "neden incelenmeli" gerekçesini verir. Türkçe büyük/küçük harf kurallarına uyar ("GERİZEKALI" → "gerizekalı") ve "Malatya" gibi içinde başka bir kelime geçen sözcüklerde yanlış alarm vermemek için tam kelime arar.

Yönetici kendi hesabını kilitleyemez ve kendi yönetici yetkisini kaldıramaz.

### 15. Yetkilendirme ve doğrulama özeti

| Katman | Kural |
|---|---|
| Site rolü | `/Admin` sayfaları yalnızca `Admin` rolüne açık; diğer herkes "Erişim engellendi" sayfasına gider |
| Giriş | Tüm gezi sayfaları ve `/api` uç noktaları giriş ister; `/api` ve `/hubs` girişsiz isteklere yönlendirme yerine **401**, yetkisiz isteklere **403** döner |
| Gezi rolü | **İzleyici** görür; **Düzenleyici** mekan, plan, harcama ve liste ekler/değiştirir; **Kurucu** ayrıca geziyi düzenler, siler ve üyeleri yönetir (`TripAccessService`) |
| Harcama | Düzenleyici yalnızca kendi ödediği harcamayı, Kurucu tüm harcamaları düzenleyip silebilir |
| SignalR | `JoinTrip` yalnızca gezinin üyesini (ya da Admin'i) o gezinin grubuna alır |
| Formlar | Tüm POST formlarında `[ValidateAntiForgeryToken]`; API girdileri DTO'lardaki `DataAnnotations` ile doğrulanır ve hatalar alan alan Türkçe döner |
| Tutarlar | Harcama tutarı ve paylar en fazla 2 ondalık; payların toplamı tutara eşit olmalı; bölüşüm kuruş kuruş yapılır |
| Bağımlılıklar | Bilinen güvenlik açığı olan paketler güncellendi: Microsoft.OpenApi 2.7.5, ASP.NET Core Identity 10.0.16 |

### 16. Sınıf içi gösterim senaryosu

Gösterim için iki tarayıcı penceresi (biri gizli pencere) yan yana açılır: solda `ayse@ortakrota.com`, sağda `demo@ortakrota.com`. İkisi aynı geziye üyedir.

1. **Giriş ve gezi:** demo hesabıyla giriş → Gezilerim → gezi detayı, davet kodu ve üyeler.
2. **Fikir Havuzu:** haritada bir noktaya tıklayıp mekan ekleme; mekan diğer pencerede anında belirir. +1 / –1 oylama ve puana göre sıralama.
3. **Günlük Plan:** mekanları günlere sürükleyip bırakma, sırayı değiştirme, saat ve not; günün rotası haritada.
4. **Bütçe:** hesap makinesi tuş takımıyla `3×300` girip eşit bölme; kişi kişi bölüşüm; bakiyeler ve hesaplaşma listesi.
5. **Yanımıza Alınacaklar:** madde ekleme, diğer pencereden işaretleme, kimin hazırladığı ve ilerleme çubuğu.
6. **Yönetim Paneli:** admin hesabıyla özet istatistikler ve 14 günlük grafik; İçerik Denetimi'nde şüpheli bir maddeyi kaldırma ve diğer pencerede anında kaybolması.
7. **Swagger ve testler:** `/swagger` sayfası; `dotnet test tests/OrtakRota.Web.Tests` ile birim testlerinin çalıştırılması.

## Haftalık ilerleme

| Hafta | Lider | Yapılanlar |
|---|---|---|
| 1 | Simge Karsavuranoğlu | Depo, proje iskeleti, EF Core + PostgreSQL, varlık sınıfları, DbContext, ilk migration, Bootstrap sayfa düzeni |
| 2 | Simge Karsavuranoğlu | ASP.NET Core Identity ile kayıt, giriş ve çıkış; Admin ve User rolleri; gezi oluşturma, listeleme, düzenleme ve silme; davet koduyla geziye katılma; gezi içi roller (Kurucu, Düzenleyici, İzleyici) |
| 3 | Simge Karsavuranoğlu | Web API: Geziler ve Mekanlar için tam CRUD, DTO'lar, Swagger; Leaflet + OpenStreetMap harita, haritaya tıklayarak konum seçme, Nominatim ile mekan arama; Fikir Havuzu sayfası |
| 4 | Simge Karsavuranoğlu | Yönetim paneli (kullanıcılar, rol atama, hesap kilitleme, gezi ve mekan yönetimi); mekanlar için +1 / –1 oylama, kullanıcı başına tek oy, puana göre sıralama |
| 5 | Rana Berkdemir | SignalR ile anlık güncelleme: TripHub ve gezi başına grup, mekan ve oy değişikliklerinin yayınlanması; istemcide canlı güncelleme, bağlantı durumu göstergesi, yeniden bağlanma ve bildirimler |
| 6 | Rana Berkdemir | Günlük plan: gün kartları, fikir havuzundan sürükle-bırak (SortableJS), gün içinde sıralama ve günler arası taşıma, saat ve not, günün rotası haritada; günlük plan Web API'si ve değişikliklerin SignalR ile yayınlanması |
| 7 | Rana Berkdemir | Bütçe: harcama ekleme ve düzenleme, hesap makinesi tuş takımıyla tutar girişi, eşit ya da kişi kişi bölüşüm, kişi başı bakiye ve hesaplaşma listesi; bütçe Web API'si ve değişikliklerin SignalR ile yayınlanması |
| 8 | Rana Berkdemir | Ortak "Yanımıza Alınacaklar" listesi: ekleme, hazır önerileri, anlık işaretleme (kimin hazırladığıyla), yerinde düzenleme, hazır olanları temizleme, ilerleme çubuğu; liste Web API'si ve SignalR ile yayınlanması · Hesaplaşma algoritmasının iyileştirilmesi (birebir eşleşmeler önce) ve xUnit birim testleri |
| 9 | Rana Berkdemir | Yönetim panelinin tamamlanması: genişletilmiş özet istatistikler, son 14 günün etkinlik grafiği, en hareketli geziler, İçerik Denetimi (şüpheli metinlerin gerekçesiyle işaretlenmesi, süzme, kaldırma ve üyelere anında yansıması) ve içerik denetimi için xUnit testleri · Hata düzeltmeleri (bağımlılık güvenlik açıkları, Türkçe harflerde aynı madde kontrolü, bütçe özetinin bozuk veride çökmemesi), yetkilendirme ve doğrulama özeti, gösterim senaryosu ve README'nin son hâli |

---

# Mobil uygulama (BLM4587 – Flutter)

## Web API'yi çalıştırma (`api/OrtakRota.Api`)

Web API, web projesiyle **aynı veritabanını** kullanır. Varlık sınıfları ve `AppDbContext`, `OrtakRota.Web` klasöründen bağlantı (link) olarak derlenir; tablolar web projesindeki migration'larla oluşturulur.

1. Yukarıdaki **2–4. adımları** uygulayın (veritabanı, User Secrets, `dotnet ef database update`). API, web projesiyle aynı `UserSecretsId` değerini kullandığı için bağlantı dizesini ayrıca girmenize gerek yoktur.
2. JWT imzalama anahtarını User Secrets'a ekleyin (en az 32 karakter; **depoya konmaz**). Rastgele bir anahtar üretip kaydetmek için:

**Windows (PowerShell):**

```powershell
cd api/OrtakRota.Api
$key = [Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }) -as [byte[]])
dotnet user-secrets set "Jwt:Key" $key
```

**macOS / Linux (Terminal):**

```bash
cd api/OrtakRota.Api
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)"
```

3. API'yi başlatın:

```bash
cd api/OrtakRota.Api
dotnet run
```

> Bilgisayarda yalnızca daha yeni bir .NET çalışma zamanı (ör. .NET 11) kuruluysa `You must install or update .NET` hatası alınır. Bu durumda .NET 10 SDK'sını kurun ya da API'yi yeni sürümle çalıştırın: `DOTNET_ROLL_FORWARD=Major dotnet run` (Windows PowerShell'de: `$env:DOTNET_ROLL_FORWARD="Major"; dotnet run`).

4. Swagger arayüzü: `http://localhost:5180/swagger`

5. Gerçek bir telefondan **Wi-Fi üzerinden** bağlanılacaksa API'yi yerel ağı dinleyen profille başlatın (telefon ve bilgisayar aynı ağda olmalı; bilgisayarın güvenlik duvarı 5180 portuna izin vermeli):

```bash
dotnet run --launch-profile lan
```

Telefon USB kablosuyla bağlıysa buna gerek yoktur; `adb reverse` yeterlidir (aşağıda *API adresinin ayarlanması*).

İlk çalıştırmada `Admin` ve `User` rolleri ile iki hazır hesap otomatik oluşturulur:

| Hesap | Şifre | Rol |
|---|---|---|
| `admin@ortakrota.com` | `Admin123` | Admin |
| `demo@ortakrota.com` | `Demo123` | User |

### Swagger'da token ile test

1. `POST /api/Auth/login` ile giriş yapın, yanıttaki `token` değerini kopyalayın.
2. Sayfanın üstündeki **Authorize** butonuna basıp token'ı yapıştırın.
3. Artık tüm uç noktalar çağrılabilir; `Admin` ve `Users` bölümleri yalnızca Admin hesabıyla çalışır (diğer kullanıcılar `403` alır). Token olmadan yalnızca `Auth` bölümündeki kayıt ve giriş çalışır, diğerleri `401` döner.
4. Token'ı panoya hatasız kopyalamak için (macOS):

```bash
curl -s -X POST http://localhost:5180/api/auth/login -H 'Content-Type: application/json' \
  -d '{"email":"demo@ortakrota.com","password":"Demo123"}' | sed -E 's/.*"token":"([^"]+)".*/\1/' | pbcopy
```

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| POST | `/api/auth/register` | Herkes | Kayıt olur (User rolü), token döner |
| POST | `/api/auth/login` | Herkes | Giriş yapar, token döner |
| GET | `/api/auth/me` | Giriş yapmış | Token sahibinin bilgileri |
| GET | `/api/profile` | Giriş yapmış | Profil ve özet sayılar: gezi, kurucusu olduğu gezi, eklediği mekan, ödediği harcama sayısı ve toplamı |
| PUT | `/api/profile` | Giriş yapmış | Ad soyadı günceller: `{ "fullName": "..." }` |
| PUT | `/api/profile/password` | Giriş yapmış | Şifre değiştirir: `{ "currentPassword", "newPassword", "confirmPassword" }` |
| GET | `/api/trips` | Giriş yapmış | Üyesi olunan geziler (Admin: tümü), `myRole` ile |
| GET | `/api/trips/{id}` | Üye | Gezi detayı (üyeler, mekan ve harcama sayısı) |
| POST | `/api/trips` | Giriş yapmış | Yeni gezi ekler, ekleyen kişi kurucu (Owner) olur |
| PUT | `/api/trips/{id}` | Kurucu / Düzenleyici | Geziyi günceller |
| DELETE | `/api/trips/{id}` | Kurucu | Geziyi siler |
| POST | `/api/trips/join` | Giriş yapmış | Davet koduyla geziye Düzenleyici olarak katılır |
| POST | `/api/trips/{id}/invite-code` | Kurucu | Davet kodunu yeniler (eski kod geçersiz olur) |
| GET | `/api/trips/{id}/members` | Üye | Gezi üyeleri ve rolleri |
| PUT | `/api/trips/{id}/members/{userId}` | Kurucu | Üyenin rolünü Düzenleyici / İzleyici yapar |
| DELETE | `/api/trips/{id}/members/{userId}` | Kurucu / kendisi | Üyeyi çıkarır; kendi kimliğiyle çağrılırsa geziden ayrılır |
| GET | `/api/trips/{tripId}/places` | Üye | Fikir havuzundaki mekanlar, puana göre sıralı (`?category=Museum` ile filtre) |
| GET | `/api/places/{id}` | Üye | Mekan detayı (puan, oylar, kendi oyun) |
| POST | `/api/trips/{tripId}/places` | Kurucu / Düzenleyici | Mekan önerir (ad, kategori, konum, adres, not) |
| PUT | `/api/places/{id}` | Ekleyen / Kurucu | Mekanı günceller |
| DELETE | `/api/places/{id}` | Ekleyen / Kurucu | Mekanı siler |
| PUT | `/api/places/{id}/vote` | Üye | `+1` / `-1` oy verir ya da oyunu değiştirir |
| DELETE | `/api/places/{id}/vote` | Üye | Oyunu geri alır |
| GET | `/api/trips/{tripId}/itinerary` | Üye | Günlük plan: gezinin her günü ve o günün sıralı mekanları |
| POST | `/api/trips/{tripId}/itinerary` | Kurucu / Düzenleyici | Fikir havuzundaki bir mekanı seçilen günün sonuna ekler (saat, not) |
| PUT | `/api/itinerary/{id}` | Kurucu / Düzenleyici | Gün, saat veya notu değiştirir; başka güne taşınırsa o günün sonuna eklenir |
| DELETE | `/api/itinerary/{id}` | Kurucu / Düzenleyici | Plandan çıkarır (mekan fikir havuzunda kalır) |
| PUT | `/api/trips/{tripId}/itinerary/days/{dayNumber}/order` | Kurucu / Düzenleyici | Günün kayıtlarını yeni sıraya göre dizer |
| GET | `/api/trips/{tripId}/expenses` | Üye | Gezinin harcamaları, payları ile (en yeni tarih en üstte) |
| GET | `/api/expenses/{id}` | Üye | Harcama detayı |
| POST | `/api/trips/{tripId}/expenses` | Kurucu / Düzenleyici | Harcama ekler: eşit bölüşüm (`participantIds`) ya da kişi kişi tutar (`shares`) |
| PUT | `/api/expenses/{id}` | Ödeyen / Kurucu | Harcamayı ve paylarını günceller |
| DELETE | `/api/expenses/{id}` | Ödeyen / Kurucu | Harcamayı siler |
| GET | `/api/trips/{tripId}/expenses/summary` | Üye | Borç özeti: kişi başı ödenen, payına düşen, bakiye ve "kim kime ne kadar ödemeli" listesi |
| GET | `/api/trips/{tripId}/checklist` | Üye | "Yanımıza Alınacaklar" listesi (önce yapılmamışlar), toplam ve tamamlanan sayısı |
| POST | `/api/trips/{tripId}/checklist` | Kurucu / Düzenleyici | Madde ekler: `{ "text": "Pasaport" }` (aynı madde iki kez eklenmez) |
| PUT | `/api/checklist/{id}` | Kurucu / Düzenleyici | Madde metnini günceller |
| PUT | `/api/checklist/{id}/done` | Kurucu / Düzenleyici | Maddeyi işaretler ya da işareti kaldırır: `{ "isDone": true }` (işaretleyen kişi kaydedilir) |
| DELETE | `/api/checklist/{id}` | Kurucu / Düzenleyici | Maddeyi siler |
| DELETE | `/api/trips/{tripId}/checklist/done` | Kurucu / Düzenleyici | Tamamlanan maddeleri topluca temizler |
| GET | `/api/users` | Admin | Tüm kullanıcılar: roller, askıda mı, gezi sayısı (`?search=` ile ad/e-posta araması) |
| GET | `/api/users/{id}` | Admin | Kullanıcı detayı ve üyesi olduğu geziler |
| PUT | `/api/users/{id}/role` | Admin | Site rolünü değiştirir: `{ "role": "Admin" }` ya da `{ "role": "User" }` (kendi rolünü ve son yöneticiyi düşüremez) |
| PUT | `/api/users/{id}/lock` | Admin | Hesabı askıya alır / açar: `{ "isLocked": true }`; askıdaki kullanıcı giriş yapamaz, elindeki token da geçersiz olur |
| GET | `/api/admin/stats` | Admin | Özet: kullanıcı, yönetici, askıdaki hesap, gezi, mekan, harcama sayıları ve toplam harcama |
| GET | `/api/admin/roles` | Admin | Site rolleri ve her roldeki kullanıcı sayısı |
| GET | `/api/admin/trips` | Admin | Sistemdeki tüm geziler: kurucu, üye/mekan/harcama sayısı, toplam harcama (`?search=`) |
| DELETE | `/api/admin/trips/{id}` | Admin | Geziyi içindeki her şeyle birlikte siler |

**Gezi içi roller:** Kurucu (Owner) her şeyi yapar; Düzenleyici (Editor) gezi bilgilerini günceller; İzleyici (Viewer) yalnızca görüntüler. Admin tüm gezilerde kurucu yetkisine sahiptir.

### Hata yanıtları

API'nin bütün hata yanıtları [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) biçiminde (`application/problem+json`) ve Türkçedir:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Bu işlem için yetkiniz yok.",
  "status": 403,
  "detail": "Bu işlem için gezideki rolünüz ya da site rolünüz yeterli değil.",
  "instance": "GET /api/admin/stats",
  "traceId": "00-..."
}
```

- **400** doğrulama hatalarında `errors` alanı alan alan Türkçe mesajları içerir.
- **401 / 403 / 404 / 405** gövdesiz kalmaz; `title` ve `detail` ne yapılması gerektiğini söyler.
- Beklenmeyen hatalarda (**500**) istemci yığın izi (stack trace) görmez; `traceId` sunucu günlüğündeki kaydı bulmaya yarar. Veritabanı çakışmaları **409** olarak döner.

Swagger sayfasında her uç noktanın Türkçe kısa açıklaması ve örnek isteği görünür (`///` XML açıklamalarından üretilir).

### Uçtan uca test

API çalışırken depo kökünde:

```bash
bash api/tests/e2e.sh
```

Betik gerçek bir senaryoyu baştan sona çalıştırır (kayıt → gezi → davet → mekan ve oy → günlük plan → harcama ve borç özeti → kontrol listesi → profil → yetki ve hata yanıtları → yönetim paneli) ve her adımı **GEÇTİ / KALDI** olarak yazar. Her çalıştırmada `@test.com` uzantılı iki test hesabı açar, oluşturduğu test gezisini sonunda siler. Windows'ta Git Bash ile çalıştırılabilir.

### API'de sık karşılaşılan sorunlar

| Hata | Sebep ve çözüm |
|---|---|
| `'Jwt:Key' bulunamadı ya da 32 karakterden kısa` | JWT anahtarı girilmemiş: yukarıdaki 2. adım |
| `'DefaultConnection' bağlantı dizesi bulunamadı` | Bağlantı dizesi User Secrets'ta yok: web kurulumundaki 3. adım |
| `You must install or update .NET` | .NET 10 çalışma zamanı yok: .NET 10'u kurun ya da `DOTNET_ROLL_FORWARD=Major dotnet run` |
| `address already in use` / port 5180 kullanımda | API zaten açık: diğer terminaldeki `dotnet run`'ı Ctrl + C ile kapatın (macOS: `lsof -nP -iTCP:5180 -sTCP:LISTEN` ile bulup `kill <PID>`) |
| Swagger'da `Failed to fetch … non ISO-8859-1 code point` | Authorize kutusuna token'la birlikte görünmeyen karakter ya da `"token":` yazısı yapıştırılmış: yalnızca `eyJ…` ile başlayan değeri yapıştırın (yukarıdaki `pbcopy` komutu) |
| `401` ve `Hesap bulunamadı ya da askıya alındı` | Hesap yönetici tarafından askıya alınmış ya da token'ın süresi (2 saat) dolmuş: yeniden giriş yapın |

## Flutter uygulamasını çalıştırma (`mobile/`)

### Gerekenler

- Flutter 3.35 veya üzeri (kontrol: `flutter --version`, `flutter doctor`)
- Android Studio + Android emülatörü (ya da USB hata ayıklaması açık bir Android cihaz)

### Adımlar

```bash
cd mobile
flutter pub get
flutter run
```

### API adresinin ayarlanması

Varsayılan adres `http://10.0.2.2:5180` olarak `lib/config/api_config.dart` dosyasında tanımlıdır. Android emülatörü bilgisayardaki `localhost`'a `10.0.2.2` adresiyle ulaşır.

Gerçek bir cihazda çalıştırırken bilgisayarın yerel IP adresini verin (API'yi de bu adresi dinleyecek şekilde başlatın):

```bash
# API tarafı
dotnet run --urls http://0.0.0.0:5180
# Mobil taraf
flutter run --dart-define=API_URL=http://192.168.1.20:5180
```

## Mobil – haftalık ilerleme

| Hafta | Lider | Yapılanlar |
|---|---|---|
| 1 | Simge Karsavuranoğlu | Web API projesi, Swagger, Trips CRUD uç noktaları, rol ve demo kullanıcı seed; Flutter projesi, go_router ile gezinme, Giriş ekranı (form doğrulama), API'den beslenen Gezilerim ve Gezi Detayı ekranları |
| 2 | Simge Karsavuranoğlu | API: JWT ile kayıt/giriş, Admin ve User rolleri, yetkilendirilmiş Trips uç noktaları, Admin'e özel kullanıcı listesi, Swagger'da Authorize |
| 3 | Simge Karsavuranoğlu | API: davet koduyla katılma, gezi içi roller (Kurucu / Düzenleyici / İzleyici), üye yönetimi, davet kodu yenileme |
| 4 | Simge Karsavuranoğlu | API: Fikir havuzu için Places uç noktaları (CRUD, kategori filtresi) ve Votes (+1/-1 oy, oyu değiştirme/geri alma, puana göre sıralama) |
| 5 | Rana Berkdemir | API: Günlük plan (ItineraryItems) uç noktaları — gün gün listeleme, ekleme, güne taşıma, sıralama, silme · Mobil (Simge): Günlük Plan ekranı, sürükle-bırak sıralama, plana mekan ekleme, günün rotası haritada |
| 6 | Rana Berkdemir | API: Ortak harcamalar (Expenses, ExpenseShares) — eşit ya da kişi kişi bölüşüm, kuruş hassasiyetinde paylaştırma; borç özeti ve en az sayıda ödemeyle hesaplaşma listesi · Mobil (Simge): Harcamalar ekranı, eşit ya da kişi kişi bölüşümlü harcama ekleme/düzenleme formu, Borç Özeti sekmesinde bakiyeler ve hesaplaşma listesi |
| 7 | Rana Berkdemir | API: Ortak "Yanımıza Alınacaklar" listesi (ChecklistItems) — ekleme, işaretleme (işaretleyen kişiyle), düzenleme, silme, tamamlananları temizleme; yalnızca Admin'e açık yönetim uç noktaları — özet istatistikler, kullanıcı arama ve detay, rol değiştirme, hesabı askıya alma, roller ve tüm geziler · Mobil (Simge): Yanımıza Alınacaklar ekranı (ilerleme çubuğu, ekleme, işaretleme, düzenleme, kaydırarak silme ve geri alma, tamamlananları temizleme); Yönetim Paneli — özet ve roller, kullanıcı arama, rol değiştirme ve askıya alma, tüm gezileri listeleme ve silme |
| 8 | Rana Berkdemir | API: Tek tip Türkçe hata yanıtları (ProblemDetails, genel hata yakalayıcı, 401/403/404 gövdeleri), Swagger açıklamaları (XML yorumlarından), profil uç noktaları (bilgiler, ad güncelleme, şifre değiştirme), uçtan uca test betiği (`api/tests/e2e.sh`) · Mobil (Simge): Profil ekranı (özet sayılar, ad düzenleme, şifre değiştirme, çıkış); telefon / tablet / geniş ekran düzenleri (gezi listesi 1-2-3 sütun, profil iki sütun); ortak yükleniyor, hata ve boş liste görünümleri, hata türüne göre simge ve Türkçe ProblemDetails mesajları |
| 9 | Rana Berkdemir | API: iki bağımlılık güvenlik açığının giderilmesi (Microsoft.OpenApi 2.7.5 — GHSA-v5pm-xwqc-g5wc, Identity 10.0.16 — GHSA-47j5-f64q-w7xc), gerçek cihaz için yerel ağ profili (`--launch-profile lan`), README'de API kurulumunun tamamlanması (macOS/Linux JWT anahtarı, .NET sürüm notu, sık karşılaşılan sorunlar), uçtan uca testle son kontrol |
