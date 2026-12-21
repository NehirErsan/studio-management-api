# Denge Studio API — Pilates stüdyosu yönetim ve üye platformu

**Ders:** Yazılım Mimarisi & İnternet Programcılığı I · İzmir Tınaztepe Üniversitesi  
**Konu:** Bir pilates stüdyosunun üyelerini, salonlarını, eğitmenlerini, ders programını, rezervasyonlarını, aidatlarını ve tahsilat raporlarını yöneten katmanlı .NET 10 Web API.
**Denge Studio (EKLENDİ):** Rol tabanlı giriş (yönetici / üye), üye paneli, bekleme listeli rezervasyon, bildirimler, **Pilates Hafıza Haritası** ve **Akıllı Devamlılık Radarı**. Ayrıntılar 6. bölümde.  
**Arayüz:** React UI deposu bu API'ye `http://localhost:5050` üzerinden bağlanır. React veriyi Supabase'den doğrudan **almaz**; her okuma ve yazma bu API'den geçer.

---

## 1. Mimari — bir istek katmanlardan nasıl geçer?

```
React (services/*.service.js)
   │  HTTP + JSON
   ▼
Controller   → isteği alır, DTO doğrulaması ([Required], [StringLength]), HTTP durumunu döndürür
   ▼
Service      → İŞ KURALI: "salona bağlı oturum varsa silme", "kapasite doluysa kaydetme", ödeme tarihi …
   ▼
IStudioRepository (sözleşme)
   ├── PostgresStudioRepository → Supabase PostgreSQL (kalıcı)
   └── MockStudioRepository     → bellek (Supabase'siz hızlı deneme)
```

- **Controller iş kuralı içermez.** Servisten gelen hata `ApiExceptionFilter` ile tek yerde HTTP'ye çevrilir:
  `ValidationException → 400`, `KeyNotFoundException → 404`, `ConflictException → 409`, Postgres FK/unique ihlali → 409, bağlantı hatası → 503.
- **Repository iş kuralı içermez;** yalnızca sayar / okur / yazar (ör. `CountSessionsByRoom`). Kararı servis verir.
- **Çift doğrulama:** DTO öznitelikleri ilk savunma hattı, `InputRules` servis içinde aynı kuralı tekrar uygular; Swagger'dan gelen istek de kuralı atlayamaz. Veritabanındaki `CHECK` ve `FOREIGN KEY` kısıtları son savunma hattıdır.

### Örnek akış: üye silme (`DeleteMember`)
| Katman | Dosya → metot | Görev |
|---|---|---|
| UI | `MembersPage.jsx` → `ConfirmDialog` → `deleteMember(member.id)` | Onay ister, satırdaki **id** gönderilir |
| HTTP | `DELETE /api/members/deleteMember/{id}` | Network'te görünen istek |
| Controller | `MembersController.Delete(int id)` | Servisi çağırır, `204 No Content` döner |
| Service | `MemberService.DeleteMember(id)` | Üye var mı? Yoksa 404 |
| Repository | `PostgresStudioRepository.DeleteMember(id)` | Tek **transaction**: oturum kayıtları → ders kayıtları → aidatlar → üye |

Silme **ada göre değil kimliğe (id)** göre yapılır; aynı adlı iki üyeden yalnızca seçilen kalkar ve sayfa yenilenince geri gelmez (kayıt veritabanından silinmiştir).

### Örnek akış: salona bağlı oturum varken salon silme
`DELETE /api/rooms/deleteRoom/1` → `RoomService.DeleteRoom` → `repository.CountSessionsByRoom(1)` > 0 ise
`ConflictException` → **409** ve şu gövde:
```json
{ "status": 409, "title": "İşlem iş kuralı nedeniyle yapılamadı.",
  "detail": "\"Salon 1\" salonuna bağlı 2 oturum var. Salonu silmeden önce bu oturumları başka bir salona taşıyın veya silin." }
```
Çözüm: `PUT /api/rooms/moveRoomSessions/1` gövde `{"targetRoomId":2}` → ardından silme 204 döner.
Kod yeri: `Services/RoomService.cs → DeleteRoom`. API atlanırsa bile `studio.sessions.room_id` yabancı anahtarı silmeye izin vermez.

---

## 2. Hazır gelen / değiştirilen / eklenen

| | Kapsam |
|---|---|
| **Hazır gelen** (dokunulmadı) | Dashboard özeti, bugünkü oturumlar, üye listeleme/ekleme/güncelleme, üyenin ders türü kayıtları, aylık aidat tanımı, dönem aidatı GET/PUT, eğitmen ücreti GET/PUT, Memory/Postgres seçimi, public demo sınırı, Dockerfile |
| **Değiştirilen** | Tüm hazır controller'lara `[Authorize(Roles = "Admin")]` · `SessionService` (N+1 sorgu kaldırıldı, kapasite; kayıt kuralları artık `BookingService`'te), `TrainerService.GetTrainers` (saatlik ücret de döner), `UpdateTrainer` (ad + ücret), `ApiExceptionFilter` (409), `Program.cs` (CORS'a PATCH/DELETE, Swagger XML açıklamaları, ReportService), modeller (`Session.Capacity`, `MembershipDue.PaidAt`) |
| **Eklenen (Denge Studio)** | Rol tabanlı giriş ve çerez oturumu · üye paneli (`api/me`) · üye profili · bekleme listesi, katılım, ders hakkı, aynı saat kuralı · bildirimler + e-posta + otomatik hatırlatma · Pilates Hafıza Haritası · Devamlılık Radarı · stüdyo ayarları · genel bakış · aidatta gecikti durumu ve ödeme yöntemi · `database/04_platform.sql` |
| **Eklenen** | Üye silme · salon / eğitmen / ders türü CRUD ve bağlı kayıt koruması · salon oturumlarını taşıma · oturum silme · üye–oturum kayıtları ve kapasite · aidat takibi (listele, ekle, ödendi/bekliyor, sil) · tahsilat raporu · `database/03_features.sql` · `scripts/smoke-test.mjs` |

## 3. Endpoint listesi (eklenenler ★)

| Alan | Metot ve yol | Başarılı | Hata |
|---|---|---|---|
| Üye | ★ `DELETE /api/members/deleteMember/{id}` | 204 | 404 |
| Salon | `GET getRooms` · ★ `GET getRoomById/{id}` · ★ `POST createRoom` · ★ `PUT updateRoom/{id}` · ★ `DELETE deleteRoom/{id}` · ★ `PUT moveRoomSessions/{id}` | 200/201/204 | 400, 404, **409** |
| Eğitmen | `GET getTrainers` · ★ `GET getTrainerById/{id}` · ★ `POST createTrainer` · ★ `PUT updateTrainer/{id}` · ★ `DELETE deleteTrainer/{id}` · `GET/PUT …TrainerFee/{id}` | 200/201/204 | 400, 404, **409** |
| Ders türü | `GET getLessonTypes` · ★ `GET getLessonTypeById/{id}` · ★ `POST createLessonType` · ★ `PUT updateLessonType/{id}` · ★ `DELETE deleteLessonType/{id}` | 200/201/204 | 400, 404, **409** |
| Program | `GET getSessions?date=&roomId=` ★`&from=&to=` · `POST createSession` · `PUT updateSession/{id}` · ★ `DELETE deleteSession/{id}` | 200/201/204 | 400, 404, 409 |
| Oturum kaydı | ★ `GET getSessionMembers/{id}` · ★ `POST addSessionMember/{id}` · ★ `DELETE removeSessionMember/{id}/{memberId}` | 200/204 | 400, 404, **409** (dolu / zaten kayıtlı) |
| Aidat | ★ `GET /api/dues/getDues?period=&status=paid\|pending` · ★ `POST createDue` · ★ `PATCH updateDueStatus/{memberId}/{period}` · ★ `DELETE deleteDue/{memberId}/{period}` | 200/201/204 | 400, 404, **409** (aynı dönem) |
| Rapor | ★ `GET /api/reports/getFinanceReport?date=yyyy-MM-dd` | 200 | 400 |

Swagger'da her endpoint'in altında Türkçe açıklaması ve dönebileceği durum kodları görünür.

### Swagger için örnek gövdeler
| İşlem | JSON |
|---|---|
| Salon / ders türü POST-PUT | `{"name":"Salon 4"}` |
| Eğitmen POST-PUT | `{"name":"Elif","hourlyFee":600}` |
| Oturum POST-PUT | `{"date":"2026-12-21","time":"19.00","lessonTypeId":1,"roomId":1,"trainerId":1,"capacity":10}` |
| Oturuma üye | `{"memberId":3}` |
| Salon oturumlarını taşı | `{"targetRoomId":2}` |
| Aidat ekle | `{"memberId":3,"period":"2026-12","amount":1000,"isPaid":false}` |
| Aidat durumu | `{"isPaid":true}` |
| Geçersiz örnek (400) | `{"name":"   "}` → `"Üye adı boş olamaz."` |

---

## 4. Raporlar — hesap yöntemi ve performans kararı

- **Tahsilat** = ödendi işaretlenmiş aidatlar; **ödeme anına (`paid_at`) göre** haftaya ve aya yazılır (kasa esası).
- **Bekleyen** = ödenmemiş aidatlar; dönemine göre gruplanır ve tahsilata **asla eklenmez**.
  Örnek: biri ödenmiş, biri bekleyen iki adet 1.000 TL aidat → tahsilat **1.000 TL**, bekleyen **1.000 TL**.
- Hafta pazartesi 00.00 – pazar 23.59, saat dilimi `Europe/Istanbul`.
- `paid_at`'i servis yazar: Bekliyor → Ödendi geçişinde şimdiki zaman, Bekliyor'a dönünce `NULL`. Veritabanında `CHECK (is_paid = (paid_at IS NOT NULL))` tutarlılığı garanti eder.

**Performans:** Toplamlar API belleğinde LINQ ile değil, veritabanında hesaplanır. Haftalık tahsilat, aylık tahsilat, aylık bekleyen ve toplam bekleyen **tek sorguda** `SUM(...) FILTER (WHERE ...)` ile bulunur (tablo bir kez taranır). 6 aylık eğilim iki `GROUP BY`, eğitmen yükü bir `LEFT JOIN … GROUP BY` sorgusudur; rapor toplam **4 sorgu** ile hazırlanır ve API'ye yalnızca sayılar taşınır. `paid_at` ve bekleyen aidatlar için kısmi indeksler (`03_features.sql`) sorguyu hızlandırır. Ders programı listesinde de hazır sürümdeki oturum başına 3 sorgu (N+1) kaldırıldı; liste sabit sayıda sorguyla gelir.

---

## 5. Çalıştırma

Ön koşul: .NET 10 SDK (veya üstü). Proje klasöründe:

```sh
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --no-build --launch-profile http          # Memory modu (veri bellekte)
```
API: http://localhost:5050 · Swagger: http://localhost:5050/swagger

### Supabase (kalıcı veri) bağlantısı

Bu teslimde API, Supabase projesindeki `studio` şemasına bağlıdır (8 tablo: `rooms`, `trainers`, `lesson_types`, `sessions`, `members`, `enrollments`, `membership_dues`, `session_bookings`).

**1. Tabloları kurun** — Supabase → **SQL Editor** → yeni sorgu:
- Boş proje: `database/00_tek_seferde_kurulum.sql` dosyasının tamamını yapıştırıp **Run** (01 + 02 + 03 + 04 birleşimi).
- `studio` şeması zaten varsa: `database/00_mevcut_sema_guncelleme.sql` (tekrar çalıştırılabilir, veri silmez).
- Önceki sürüm kuruluysa yalnızca `database/04_platform.sql` (Denge Studio tabloları; veri silmez).
- Ayrı ayrı çalıştırmak isterseniz sıra: `01_schema.sql` → `02_seed.sql` → `03_features.sql` → `04_platform.sql`.

**2. Backend rolüne parola verin** (yalnızca SQL Editor'da; dosyaya yazmayın):
```sql
ALTER ROLE studio_backend PASSWORD '<güçlü-parola>';
```

**3. Bağlantıyı kaydedip API'yi başlatın** — Mac'te Finder'dan `scripts/supabase-baglan.command` dosyasına çift tıklayın ve parolayı girin. Betik bağlantıyı **user-secrets**'a yazar (repoya girmez) ve API'yi Postgres modunda açar. Betikteki `REF` ve `HOST` satırları Supabase → **Connect → Session pooler** bilgileridir; başka projede bu iki satırı değiştirin.

Elle kurmak isterseniz (Windows dahil):
```sh
dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<pooler-host>;Port=5432;Database=postgres;Username=studio_backend.<project-ref>;Password=<parola>;SSL Mode=Require;Timeout=15"
Storage__Provider=Postgres dotnet run --launch-profile http          # Mac
$env:Storage__Provider="Postgres"; dotnet run --launch-profile http   # Windows PowerShell
```
Sonraki açılışlarda yalnızca `scripts/api-postgres.command` yeterlidir. Bağlantı veya şema eksikse API anlaşılır hata ile durur; sessizce Memory'ye dönmez.

> Supabase'in *publishable / anon* anahtarı bu projede **kullanılmaz**: React veritabanına doğrudan bağlanmaz ve `studio` şeması Data API'ye açılmaz. Backend, en az yetkili `studio_backend` rolüyle doğrudan PostgreSQL'e bağlanır (RLS açık, `anon`/`authenticated` erişimi kapalı).

### Kalıcılığı gösterme
Swagger'da `POST /api/members/createMember` → `{"name":"Kalıcı Örnek"}` → dönen `id` ile `GET getMemberById/{id}`. API'yi `Ctrl+C` ile kapatıp Postgres moduyla yeniden başlatın, aynı GET kaydı döndürür; Supabase **Table Editor → studio.members** tablosunda da görünür.

### Uçtan uca test
`scripts/derle-test.command`: API'yi derler, bellek modunda geçici olarak açar, testi çalıştırır ve kapatır. Çalışan bir API'ye karşı:
```sh
node scripts/smoke-test.mjs http://localhost:5050
# yönetici hesabı varsa:
STUDIO_ADMIN_USER=<kullanıcı> STUDIO_ADMIN_PASSWORD=<şifre> node scripts/smoke-test.mjs http://localhost:5050
```
Son çalıştırma: bellek modunda ve **Supabase (Postgres) üzerinde 62/62 başarılı**.
Kontroller: yönergedeki 27 senaryo (aynı adlı üye silme, boş ad 400, bağlı oturum 409, kapasite 409, yanlış oturum kaydını kaldırma, salon taşıma, aidat, 1.000 / 1.000 rapor) + Denge Studio: oturumsuz 401, hatalı giriş 401, üye → yönetici ucu 403, yönetici → üye ucu 403, üye yalnızca kendi verisi, aynı saatte ikinci ders 409, kontenjan 409, bekleme listesi ve otomatik derse alma, iptalde ders hakkı iadesi, ders hakkı bitince 409, pasif üye 409, hafıza haritası, radar, gecikti durumu, ödeme yöntemi, ayar doğrulama, çıkış ve silinen üyenin oturumunun düşmesi. Hiç yönetici yoksa test rastgele şifreli geçici bir yönetici kurar; test kendi kayıtlarını sonunda siler.

---

## 6. Denge Studio platformu (EKLENDİ)

### 6.1 Kimlik doğrulama ve rol yetkilendirmesi
- **Çerez oturumu (ASP.NET Core Cookie Authentication):** Girişte sunucu şifreli ve imzalı `denge_auth` çerezini yazar: `HttpOnly` (JavaScript okuyamaz), `SameSite=Strict` (başka siteden gönderilemez). Yönetici oturumu 12 saat, üye oturumu 30 gün sürer; kullanıldıkça uzar.
- **Roller:** `Admin` ve `Member`. Hazır gelen tüm controller'lar ve yönetici uçları `[Authorize(Roles = "Admin")]`, üye uçları `[Authorize(Roles = "Member")]` ile korunur. Oturum yoksa **401**, yanlış rol **403** döner. Üye, tarayıcıda adresi değiştirse bile yönetici verisi alamaz.
- **Üye yalnızca kendi verisini görür:** `api/me/*` uçlarının adresinde üye numarası yoktur; kimlik her zaman çerezden okunur (`MeController.MemberId`).
- **Her istekte doğrulama:** `OnValidatePrincipal`, çerezdeki hesabın hâlâ var olup olmadığını kontrol eder; silinen üyenin oturumu anında düşer.
- **Şifreler:** PBKDF2-SHA256, 100.000 tur, rastgele tuz (`Services/Passwords.cs`). Hatalı girişte "kullanıcı yok" ile "şifre yanlış" ayırt edilmez. Giriş uçları IP başına dakikada 10 istekle sınırlıdır (**429**).
- **İlk kurulum:** Hiç yönetici yoksa `POST /api/auth/setupAdmin` ilk hesabı oluşturur, sonra bu uç **409** döner. Depoda hiçbir hazır şifre yoktur.
- **Şifremi unuttum:** `forgotPassword` 6 haneli, 15 dakika geçerli bir kod üretir ve yalnızca özetini saklar. Kod API konsoluna `[ŞİFRE SIFIRLAMA]` satırı olarak yazılır; SMTP ayarlıysa yöneticinin e-postasına da gider. En fazla 5 hatalı deneme yapılabilir.
- **Swagger:** Önce `POST /api/auth/adminLogin` çağrılır. Çerez aynı adreste olduğu için sonraki istekler otomatik yetkilidir.

### 6.2 Yeni uçlar
| Alan | Uçlar |
|---|---|
| Giriş (`api/auth`) | `getSetupStatus`, `setupAdmin`, `adminLogin`, `memberLogin` (ad soyad + şifre), `logout`, `me`, `forgotPassword`, `resetPassword` |
| Üye paneli (`api/me`, Member) | `getSummary`, `getSchedule?from&to`, `getBookings`, `bookSession/{id}`, `cancelBooking/{id}`, `joinWaitlist/{id}`, `leaveWaitlist/{id}`, `getPayments`, `getNotifications`, `markNotificationRead/{id}`, `markAllNotificationsRead`, `getJourney`, `changePassword` |
| Üye profili (`api/member-profiles`) | `getProfiles`, `getProfile/{id}` (profil kartı: geçmiş, yaklaşan, ödemeler), `createMember`, `updateProfile/{id}`, `setActive/{id}`, `setPassword/{id}` |
| Oturum (`api/sessions`) | `setAttendance/{id}/{memberId}`, `getWaitlist/{id}`, `addToWaitlist/{id}`, `removeFromWaitlist/{id}/{memberId}` |
| Hafıza Haritası (`api/journey`) | `getJourney/{memberId}`, `addGoal`, `setGoalCompleted`, `deleteGoal`, `addNote`, `deleteNote` |
| Radar (`api/radar`) | `getRadar`, `sendReminders` |
| Bildirim (`api/notifications`) | `getNotifications`, `sendNotification`, `runReminders`, `getEmailStatus` |
| Ayarlar / genel bakış | `api/settings/getSettings`, `updateSettings` · `api/overview/getOverview` |
| Aidat (değişti) | Yanıtta `status` (`paid` / `pending` / `overdue`), `paymentMethod`, `dueDate`; `getDues?status=overdue`; `createDue` ve `updateDueStatus` gövdesinde `paymentMethod` (`nakit` / `kart` / `havale`) |

### 6.3 Rezervasyon kuralları (`BookingService` — yönetici ve üye aynı kuralları kullanır)
Kurallar `PostgresPlatformRepository.TryReserve` içinde **tek transaction** ve oturum satırı kilidi (`FOR UPDATE`) altında kontrol edilir; eşzamanlı isteklerde kontenjan aşılamaz.
1. Kontenjan doluysa **409**; üyeye bekleme listesi önerilir.
2. Aynı üye aynı saat aralığında (60 dakikadan yakın) iki derse kayıt olamaz (**409**).
3. Ders hakkı bitmişse kayıt olmaz (`lesson_credits`; `NULL` = sınırsız paket). Rezervasyon 1 hak düşer, iptal edilince iade edilir.
4. Pasif veya üyelik süresi dolmuş üye kayıt yaptıramaz.
5. Üye, ders saatine *iptal süresinden* (ayarlar, varsayılan 2 saat) az kala çevrim içi iptal yapamaz.
6. Yer açılınca (iptal, kayıt kaldırma, kapasite artışı) bekleme listesindeki ilk uygun üye otomatik derse alınır ve bildirim gönderilir.
7. Ders geçmişi: saati geçmiş rezervasyon "katıldı" sayılır; yönetici "gelmedi" işaretlerse sayılmaz (`session_bookings.attended`). İptaller `booking_cancellations` tablosuna yazılır.

### 6.4 Pilates Hafıza Haritası ve Akıllı Devamlılık Radarı
- **Hafıza Haritası (`JourneyService`):** Toplam katılım, son 6 ayın devamlılık grafiği, kişisel hedefler (hedef ders sayısına ulaşınca otomatik tamamlanır), eğitmen notları ve yolculuğun başlangıç tarihi gösterilir. Bir sonraki kilometre taşı 1, 5, 10, 20, 25… dizisinden seçilir; "Pilates yolculuğunda 3. ayın!" gibi mesajlar bu verilerden üretilir.
  - Rozetler: İlk Ders, 10 / 25 / 50 Ders Tamamlandı, Düzenli Katılım (art arda 4 hafta, her hafta en az bir ders), Hedef Tamamlandı.
  - Rozetler saklanmaz; her istekte gerçek kayıtlardan hesaplanır, bu yüzden veriyle çelişemez.
- **Devamlılık Radarı (`RadarService`):** Tahmin yapmaz; yalnızca gerçek kayıtlara bakar. `GetMemberActivity` tek SQL sorgusuyla her üyenin son katılımını, katılım sayısını ve iptallerini getirir. Üç liste üretir:
  - son katılımı *devamsızlık eşiğinden* eski olan aktif üyeler,
  - üyeliği *hatırlatma süresi* içinde biten üyeler,
  - son 30 günde *iptal eşiği* kadar veya daha fazla iptal eden üyeler.

  Yönetici seçtiği üyelere düzenlenebilir, nazik bir hatırlatma gönderir.

### 6.5 Bildirimler ve e-posta
- Bildirim önce veritabanına (`notifications`) yazılır ve üye panelinde görünür. SMTP ayarlıysa ve üyenin e-posta adresi varsa e-postayla da gönderilir. Gönderim sonucu `email_status` alanına yazılır.
- `ReminderBackgroundService` 6 saatte bir çalışır: üyeliği bitmek üzere olanlara ve son ödeme günü geçmiş aidatı olanlara hatırlatma oluşturur. `dedupe_key` sayesinde aynı konu için ikinci hatırlatma gitmez.
- SMTP ayarları yalnızca user-secrets'a yazılır (repoya girmez). Gmail için 16 haneli "uygulama şifresi" kullanılır:
```sh
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Port" "587"
dotnet user-secrets set "Smtp:User" "<adres@gmail.com>"
dotnet user-secrets set "Smtp:Password" "<uygulama-şifresi>"
dotnet user-secrets set "Smtp:From" "<adres@gmail.com>"
```

### 6.6 Veritabanı (`database/04_platform.sql`)
- Yeni tablolar: `admin_users`, `member_profiles`, `booking_cancellations`, `session_waitlist`, `notifications`, `member_goals`, `trainer_notes`, `settings`.
- Mevcut tablolara eklenen sütunlar: `session_bookings.attended`, `membership_dues.payment_method`.
- Tüm yeni tablolarda RLS açıktır ve yalnızca `studio_backend` rolüne gerekli yetkiler verilir. Üye silinince bağlı kayıtlar `ON DELETE CASCADE` ile temizlenir.
- Yeni veriler ayrı bir `IPlatformRepository` sözleşmesinden gelir (`PostgresPlatformRepository` / `MemoryPlatformRepository`). Böylece yönergedeki `IStudioRepository` sözleşmesi ve hazır uçların JSON biçimi değişmedi.

## 7. Proje yapısı

```
Controllers/   HTTP giriş noktaları (Members, Rooms, Trainers, LessonTypes, Sessions, Dues★, Reports★, Auth★, Me★, PlatformControllers★) + ApiExceptionFilter
Services/      İş kuralları (MemberService, RoomService, SessionService, MembershipFeeService, ReportService★, AuthService★, BookingService★,
               JourneyService★, RadarService★, NotificationService★, MeService★, MemberProfileService★, SettingsService★, OverviewService★, Passwords★)
Repositories/  IStudioRepository + Postgres/Mock · IPlatformRepository★ + PostgresPlatformRepository★ / MemoryPlatformRepository★
Models/        Veri kayıtları (Session, MembershipDue, SessionBooking★, ReportRows★, PlatformModels★ …)
DTOs/          JSON istek/yanıt sözleşmeleri (DueDtos★, ReportDtos★, PlatformDtos★ …)
database/      01_schema.sql, 02_seed.sql, 03_features.sql★, 04_platform.sql★
scripts/       smoke-test.mjs★ ve hazır PowerShell doğrulama betikleri
```

## 8. Git akışı
- `main`: hocanın gönderdiği başlangıç sürümü (ilk commit).
- `developer`: tüm geliştirmeler, her özellik ayrı ve açıklamalı commit (`feat(members)`, `feat(catalog)`, `feat(sessions)`, `feat(dues)`, `feat(reports)`, `feat(db)` …).
- Doğrulama sonrası `developer → main` Pull Request.

## 9. Başlangıç reposu
Hocanın gönderdiği **Studio Management API** başlangıç projesi (controller tabanlı .NET 10 Web API, Memory/Postgres repository, Swagger). Bu depodaki ilk commit o sürümdür; sonraki tüm commit'ler kendi katkılarımdır.
