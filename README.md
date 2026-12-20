# Studio Management API — Pilates stüdyosu yönetim sistemi

**Ders:** Yazılım Mimarisi & İnternet Programcılığı I · İzmir Tınaztepe Üniversitesi  
**Konu:** Bir pilates stüdyosunun üyelerini, salonlarını, eğitmenlerini, ders programını, üye–oturum kayıtlarını, aidatlarını ve tahsilat raporlarını yöneten katmanlı .NET 10 Web API.  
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
| **Değiştirilen** | `SessionService` (N+1 sorgu kaldırıldı, kapasite), `TrainerService.GetTrainers` (saatlik ücret de döner), `UpdateTrainer` (ad + ücret), `ApiExceptionFilter` (409), `Program.cs` (CORS'a PATCH/DELETE, Swagger XML açıklamaları, ReportService), modeller (`Session.Capacity`, `MembershipDue.PaidAt`) |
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

1. Supabase → proje → **SQL Editor**'da sırayla çalıştırın:
   `database/01_schema.sql` → `database/02_seed.sql` → `database/03_features.sql`
   (01: `studio` şeması, 7 tablo, ilişkiler, RLS ve `studio_backend` rolü; 03: oturum kayıtları, kapasite, ödeme tarihi, indeksler, yetkiler.)
2. Backend rolüne parola verin (yalnızca SQL Editor'da, dosyaya yazmayın):
   `ALTER ROLE studio_backend PASSWORD '<güçlü-parola>';`
3. **Connect** panelinden *Session pooler* host ve portunu alın. Kullanıcı adı `studio_backend.<project-ref>` biçimindedir.
4. Bağlantı dizesini yalnızca **user-secrets**'a yazın (repoya girmez):
   ```sh
   dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<pooler-host>;Port=5432;Database=postgres;Username=studio_backend.<project-ref>;Password=<parola>;SSL Mode=Require;Timeout=15"
   ```
5. Postgres moduyla başlatın:
   ```sh
   Storage__Provider=Postgres dotnet run --launch-profile http        # Mac
   $env:Storage__Provider="Postgres"; dotnet run --launch-profile http # Windows PowerShell
   ```
   Bağlantı veya şema eksikse API anlaşılır hata ile durur; sessizce Memory'ye dönmez.

> Supabase'in *publishable / anon* anahtarı bu projede **kullanılmaz**: React veritabanına doğrudan bağlanmaz ve `studio` şeması Data API'ye açılmaz. Backend, en az yetkili `studio_backend` rolüyle doğrudan PostgreSQL'e bağlanır.

### Kalıcılığı gösterme
Swagger'da `POST /api/members/createMember` → `{"name":"Kalıcı Örnek"}` → dönen `id` ile `GET getMemberById/{id}`. API'yi `Ctrl+C` ile kapatıp Postgres moduyla yeniden başlatın, aynı GET kaydı döndürür; Supabase **Table Editor → studio.members** tablosunda da görünür.

### Uçtan uca test
API çalışırken ikinci terminalde:
```sh
node scripts/smoke-test.mjs http://localhost:5050
```
27 kontrol: aynı adlı üye silme, boş ad 400, bağlı oturum 409, kapasite 409, yanlış oturum kaydını kaldırma, salon taşıma, aidat ekleme/durum/silme ve 1.000 / 1.000 rapor örneği. Test kendi kayıtlarını sonunda siler.

---

## 6. Proje yapısı

```
Controllers/   HTTP giriş noktaları (Members, Rooms, Trainers, LessonTypes, Sessions, Dues★, Reports★) + ApiExceptionFilter
Services/      İş kuralları (MemberService, RoomService, SessionService, MembershipFeeService, ReportService★, InputRules, ConflictException★)
Repositories/  IStudioRepository sözleşmesi, PostgresStudioRepository, MockStudioRepository
Models/        Veri kayıtları (Session, MembershipDue, SessionBooking★, ReportRows★ …)
DTOs/          JSON istek/yanıt sözleşmeleri (DueDtos★, ReportDtos★ …)
database/      01_schema.sql, 02_seed.sql, 03_features.sql★
scripts/       smoke-test.mjs★ ve hazır PowerShell doğrulama betikleri
```

## 7. Git akışı
- `main`: hocanın gönderdiği başlangıç sürümü (ilk commit).
- `developer`: tüm geliştirmeler, her özellik ayrı ve açıklamalı commit (`feat(members)`, `feat(catalog)`, `feat(sessions)`, `feat(dues)`, `feat(reports)`, `feat(db)` …).
- Doğrulama sonrası `developer → main` Pull Request.

## 8. Başlangıç reposu
Hocanın gönderdiği **Studio Management API** başlangıç projesi (controller tabanlı .NET 10 Web API, Memory/Postgres repository, Swagger). Bu depodaki ilk commit o sürümdür; sonraki tüm commit'ler kendi katkılarımdır.
