# StudioManagement — Yazılım Mimarisi

İzmir Tınaztepe Üniversitesi için hazır, controller tabanlı .NET 10 Web API.
Öğrenci backend yazmadan projeyi çalıştırır, bir isteği katmanlar boyunca izler
ve JSON yanıtını React panelinde kullanır. Tek C# projesi: `StudioManagement.csproj`.

## Çalıştırma

Ön koşul: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
İlk çalıştırmada NuGet paketlerini indirmek için internet gerekir. Docker,
Supabase hesabı veya anahtar gerekmez.

ZIP'i çıkarın ve `studio-management-api` klasöründe terminal açın.
Mac / VS Code terminali ve Windows / PowerShell için komutlar aynıdır:

```sh
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --no-build --launch-profile http
```

API: **http://localhost:5050** — Swagger: **http://localhost:5050/swagger/index.html**.
Terminalde çalışan API'yi `Ctrl+C` ile durdurun. VS Code'da klasörü açıp terminali
kullanabilirsiniz. Windows Visual Studio'da .NET 10 destekleyen sürümle
`StudioManagement.csproj` dosyasını açın, `http` profilini seçip çalıştırın.
Swagger yalnızca `Development` ortamında açıktır; `http` profili bu ortamı ayarlar.
Yerel örnek HTTP kullanır, HTTPS sertifikası kurulumu gerektirmez.

## Derste izlenecek istek

Swagger'da `GET /api/dashboard/getDashboardSummary` → **Try it out** → **Execute** →
**Response body** alanını okuyun:

```json
{"rooms":3,"members":12,"trainers":4}
```

1. `Controllers/DashboardController.cs` → `GetSummary()`: HTTP isteğini alır,
   servisi çağırır ve `Ok(...)` ile 200 döndürür.
2. `Services/DashboardService.cs` → `GetSummary()`: repository'den gelen
   koleksiyonların `Count` değerlerini hesaplar.
3. `Repositories/IStudioRepository.cs` → `GetRooms()`, `GetMembers()`,
   `GetTrainers()`: veri erişim sözleşmesidir.
4. Çalışan repository: varsayılan `Repositories/MockStudioRepository.cs`
   koleksiyonları; Postgres seçildiğinde `Repositories/PostgresStudioRepository.cs`
   aynı metotlarla `studio` şemasındaki tabloları okur.
5. `DTOs/DashboardSummaryDto.cs`: servis bu DTO'yu oluşturur; controller'ın
   yanıtı ASP.NET Core tarafından camelCase JSON'a çevrilir.

### Bir endpoint'in dosyasını nasıl bulursunuz?

Önce Swagger'da metodu ve adresi bulun. `Controllers/` altında ilgili
`[Route]` satırını açın ve controller'ın kurucusunda adı yazan servise geçin.
İş kuralını servis, veriyi okuma ve yazmayı repository üstlenir.

| Alan | HTTP giriş noktası | İş kuralının dosyası |
|---|---|---|
| Özet kartları | `DashboardController.cs` | `DashboardService.cs` |
| Salonlar | `RoomsController.cs` | `RoomService.cs` |
| Eğitmenler ve saatlik ücret | `TrainersController.cs` | `TrainerService.cs` |
| Ders türleri | `LessonTypesController.cs` | `LessonTypeService.cs` |
| Ders programı | `SessionsController.cs` | `SessionService.cs` |
| Üye listesi ve üye adı | `MembersController.cs` | `MemberService.cs` |
| Üyenin ders seçimleri | `MembersController.cs` | `MemberLessonService.cs` |
| Aylık aidat ve dönem ödemesi | `MembersController.cs` | `MembershipFeeService.cs` |

Örneğin `PUT /api/trainers/updateTrainerFee/1` için
`TrainersController.UpdateFee → TrainerService.UpdateTrainerFee →
IStudioRepository.UpdateTrainer` yolunu izleyin. Ücretin geçerli olup olmadığını
servis kontrol eder; çalışan repository tutarı kaydeder.

Controller dosyaları `Controllers/`, tabloda adı geçen servisler `Services/`
altındadır. `Repositories/IStudioRepository.cs` ortak veri erişim sözleşmesidir:
`MockStudioRepository.cs` bellekle, `PostgresStudioRepository.cs` PostgreSQL'le
çalışır. `Models/` veri kayıtlarını, `DTOs/` JSON istek ve yanıt sözleşmelerini
tutar. `Program.cs` servisleri ve çalışan repository'yi bağlar, CORS'u ve public
demo sınırını ayarlar.

`Program.cs`, `Storage:Provider` ayarına göre repository'yi kaydeder.
Bellek repository'si `Singleton` olduğu için tüm HTTP istekleri aynı veriyi görür;
servisler `Scoped` olduğu için her istekte oluşturulur. Üye ekleyince özetin
üye sayısı da artar; sayılar sabit JSON değildir.

`GET /api/sessions/getTodaySessions` başlangıç yanıtı:

```json
[
  {"id":1,"time":"17.00","lesson":"Reformer","room":"Salon 1","trainer":"Ece"},
  {"id":2,"time":"18.00","lesson":"Mat Pilates","room":"Salon 2","trainer":"Deniz"}
]
```

`SessionService.GetToday()` tarihi her istekte `StudioClock.Today` üzerinden
İzmir'in saat dilimi olan `Europe/Istanbul` ile bulur. Saat alanı `HH.mm`
biçiminde metindir. Ders türü (`LessonType`), tarih/saat ve seçim kimliklerini
tutan oturumdan (`Session`) ayrıdır. Model veri yapısını, DTO JSON sözleşmesini
temsil eder. C# `record` ifadeleri değiştirilemez veri kayıtlarıdır;
`with` bir kaydın değiştirilmiş kopyasını oluşturur.

## UI → API eşlemesi

React’in Network panelinde isteğin amacı URL’den okunur: örneğin `getMembers`
üye listesini getirir, `updateMember/13` 13 numaralı üyeyi günceller. Aşağıdaki
açıklayıcı yollar API’nin tek geçerli yollarıdır; eski kısa yollar kaldırıldı.
POST yanıtındaki `Location`, kaydın açıklayıcı GET yolunu gösterir.

Tablodaki JSON yanıt örneğidir; listeler kısaltılmıştır. `{id}` sayıdır,
`{period}` `yyyy-MM` biçimindedir. Tutarlar TRY, eğitmen ücreti saatliktir.

| UI ekranı | HTTP metodu / route | Service metodu | Örnek yanıt JSON |
|---|---|---|---|
| HomePage kartları | GET `/api/dashboard/getDashboardSummary` | DashboardService.GetSummary | `{"rooms":3,"members":12,"trainers":4}` |
| ScheduleTable | GET `/api/sessions/getTodaySessions` | SessionService.GetToday | `[{"id":1,"time":"17.00","lesson":"Reformer","room":"Salon 1","trainer":"Ece"}]` |
| Salonlar / oturum seçimi | GET `/api/rooms/getRooms` | RoomService.GetRooms | `[{"id":1,"name":"Salon 1"}]` |
| Eğitmenler / oturum seçimi | GET `/api/trainers/getTrainers` | TrainerService.GetTrainers | `[{"id":1,"name":"Ece"}]` |
| Eğitmen ücreti | GET `/api/trainers/getTrainerFee/{id}`, PUT `/api/trainers/updateTrainerFee/{id}` | TrainerService.GetTrainerFee / UpdateTrainerFee | `{"trainerId":1,"hourlyFee":600,"currency":"TRY"}` |
| Ders türü seçimi | GET `/api/lesson-types/getLessonTypes` | LessonTypeService.GetLessonTypes | `[{"id":1,"name":"Reformer"}]` |
| Ders Programı | GET `/api/sessions/getSessions?date=2026-12-03&roomId=1` | SessionService.GetSessions | `[{"id":1,"date":"2026-12-03","time":"17.00","lessonTypeId":1,"lesson":"Reformer","roomId":1,"room":"Salon 1","trainerId":1,"trainer":"Ece"}]` |
| Oturum detayı / kaydet | GET `/api/sessions/getSessionById/{id}`, PUT `/api/sessions/updateSession/{id}`, POST `/api/sessions/createSession` | SessionService.GetById / Update / Create | `{"id":5,"date":"2026-12-03","time":"19.00","lessonTypeId":1,"lesson":"Reformer","roomId":1,"room":"Salon 1","trainerId":1,"trainer":"Ece"}` |
| Üyeler | GET `/api/members/getMembers` | MemberService.GetMembers | `[{"id":1,"name":"Örnek Üye 01"}]` |
| Üye detayı / kaydet | GET `/api/members/getMemberById/{id}`, PUT `/api/members/updateMember/{id}`, POST `/api/members/createMember` | MemberService.GetById / Update / Create | `{"id":13,"name":"Kurgusal Üye"}` |
| Üyenin dersleri | GET `/api/members/getMemberLessons/{id}`, PUT `/api/members/updateMemberLessons/{id}` | MemberLessonService.GetLessons / UpdateLessons | `{"memberId":1,"lessons":[{"id":1,"name":"Reformer"}]}` |
| Aylık aidat tanımı | GET `/api/members/getMemberMonthlyFee/{id}`, PUT `/api/members/updateMemberMonthlyFee/{id}` | MembershipFeeService.GetMonthlyFee / UpdateMonthlyFee | `{"memberId":1,"monthlyFee":1800,"currency":"TRY"}` |
| Dönem ödeme durumu | GET `/api/members/getMemberDue/{id}/{period}`, PUT `/api/members/updateMemberDue/{id}/{period}` | MembershipFeeService.GetDue / UpdateDue | `{"memberId":1,"period":"2026-12","amount":1800,"isPaid":true,"isRecorded":true,"currency":"TRY"}` |

Tarih ve salon filtreleri isteğe bağlıdır; beraber kullanılırsa iki koşul da
uygulanır. `date` İzmir yerel günüdür; UTC zaman damgası değildir.
POST işlemleri 201 ve okunabilir kaydın `Location` başlığını; PUT işlemleri
200 ve güncel DTO'yu döndürür.

Swagger'ın **Request body** alanında kullanılabilecek yazma örnekleri:

| İşlem | Gönderilecek JSON |
|---|---|
| Oturum POST / PUT | `{"date":"2026-12-03","time":"19.00","lessonTypeId":1,"roomId":1,"trainerId":1}` |
| Üye POST / PUT | `{"name":"Kurgusal Üye"}` |
| Üyenin derslerini PUT | `{"lessonTypeIds":[1,3]}` |
| Aylık aidatı PUT | `{"monthlyFee":2200}` |
| Dönem ödemesini PUT | `{"amount":2200,"isPaid":true}` |
| Eğitmen ücretini PUT | `{"hourlyFee":650}` |

Örnek oturum tarihini bugüne uyarlayın. PUT gönderdiğiniz alanları tamamen
değiştirir; derslerde `[]` tüm kayıtları kaldırır. Üyenin dersleri ders türü
kayıtlarıdır, belirli bir oturuma katılım listesi değildir. Yeni üyenin aidatı
0, ders listesi boştur. Aylık aidat tanımı ödeme kaydı oluşturmaz. Bir dönem
henüz kaydedilmediyse GET, aylık tutarı öneri olarak `isPaid:false` ve
`isRecorded:false` ile döndürür. Dönem PUT işlemi tutarı ve ödeme durumunu
kaydeder. Sonraki aylık ücret değişiklikleri kayıtlı dönemleri değiştirmez.

## React bağlantısı

React arayüzü ayrı `studio-management-ui` deposundadır. Vite varsayılan adresi
`http://localhost:5173`, `appsettings.json` → `Cors:AllowedOrigins` içinde izinlidir.
Başka bir yerel port kullanıyorsanız yalnızca o origin'i ekleyip API'yi yeniden
başlatın. `127.0.0.1` ile `localhost` farklı origin'lerdir.

```js
const apiUrl = (import.meta.env.VITE_API_URL || "http://localhost:5050").replace(/\/$/, "");
const response = await fetch(`${apiUrl}/api/dashboard/getDashboardSummary`);
if (!response.ok) throw new Error("Özet alınamadı");
const summary = await response.json(); // summary.rooms, summary.members, summary.trainers

const sessionsResponse = await fetch(`${apiUrl}/api/sessions/getTodaySessions`);
if (!sessionsResponse.ok) throw new Error("Oturumlar alınamadı");
const sessions = await sessionsResponse.json(); // id, time, lesson, room, trainer
```

React Oda kartı doğrudan **`summary.rooms`** okur:
`<div>Oda: {summary.rooms}</div>`. Başlangıçta `3` görünür. Tablo satırları
`session.id`, `session.time`, `session.lesson`, `session.room`, `session.trainer`
alanlarını kullanır; `roomCount` veya `trainerName` gibi alanlar yoktur.

`Toolbar` içindeki `studio.name` yerel kalır. Sidebar, DashboardLayout,
AppFooter ve henüz tanımlanmamış Raporlar için endpoint yoktur.

## Örnek veri ve kalıcılık

Veriyi `Repositories/MockStudioRepository.cs` içinde değiştirin. Üç salon,
dört eğitmen, on iki kurgusal üye, üç ders türü, ders kayıtları ve ödenmiş /
ödenmemiş aidat örnekleri hazırdır. Oturumlar ilk veri oluşturulurken bugün,
dün ve yarına göre yerleştirilir. Uygulama günlerce açık kalırsa bu oturumların
tarihleri ilerlemez; yeni gün örneklerini almak için yeniden başlatın.

**Varsayılan Memory modunda yeniden başlatma bütün değişiklikleri sıfırlar.**
Postgres modunda değişiklikler veritabanında kalır. Giriş sistemi ve gerçek
ödeme entegrasyonu yoktur. Public demo yalnızca sentetik Memory verisi kullanır;
bu modda bugünkü örnek oturumların günü her okumada güncellenir.

## Aynı projede Supabase PostgreSQL (isteğe bağlı, yerel backend)

Bu adımlar yerel bellek örneği için gerekli değildir. SQL dosyaları mevcut
C# modellerinden türetilmiştir; daha önce var olan bir Supabase şeması varsayılmaz.

| Model | `studio` tablosu ve sütunları |
|---|---|
| Room | `rooms(id, name)` |
| Trainer | `trainers(id, name, hourly_fee)` |
| LessonType | `lesson_types(id, name)` |
| Session | `sessions(id, session_date, start_time, lesson_type_id, room_id, trainer_id)` |
| Member | `members(id, name, monthly_fee)` |
| Enrollment | `enrollments(member_id, lesson_type_id)` |
| MembershipDue | `membership_dues(member_id, period, amount, is_paid)` |

DTO'daki `lesson`, `room`, `trainer` ilgili kimliklerden okunur; `currency`
servisin `TRY` değeridir, `isRecorded` dönem kaydının varlığından hesaplanır.
JSON saat metni SQL `time` alanına çevrilir. Üye ve oturum kimliklerini DB üretir.

1. Ayrılmış boş bir Supabase ders projesinde **SQL Editor** açın; yönetici
   (`postgres`) rolüyle önce `database/01_schema.sql`, sonra `database/02_seed.sql`
   içeriğini çalıştırın. İlk dosya `studio` şemasını, yedi tabloyu, ilişkileri,
   RLS ve `studio_backend` rolünü oluşturur. İsimler zaten varsa hata verir;
   mevcut şemayı silmeyin. İkinci dosya yalnızca sentetik veri ekler ve tekrar
   çalıştırıldığında mevcut kayıtları ezmez. Tarihler ilk seed gününe göredir.
2. `studio_backend` için özel bir yönetici oturumunda güçlü bir parola atayın:
   `ALTER ROLE studio_backend PASSWORD '<yalnızca sizin belirlediğiniz parola>';`.
   Gerçek parolayı proje dosyasına veya paylaşılacak SQL'e kaydetmeyin.
3. Supabase **Connect** panelinden host, port ve database bilgisini alın.
   Direct bağlantıda kullanıcı `studio_backend`; IPv4 gereken ortamda
   **Session pooler** kullanıcı adı `studio_backend.<project-ref>` olur.
   Pooler host ve portunu panelden aynen alın; varsaymayın.
4. Bağlantıyı yalnızca backend user-secrets'e kaydedin (proje klasöründe):

```sh
dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<host>;Port=<port>;Database=postgres;Username=<backend-kullanici>;Password=<parola>;SSL Mode=VerifyFull;Timeout=15"
```

Sertifika doğrulaması için Supabase'in sağladığı CA gerekirse bağlantıya
`Root Certificate=<yerel-sertifika-yolu>` ekleyin; doğrulamayı kapatmayın.
Alternatif backend ortam değişkeninin tam adı **`ConnectionStrings__StudioDatabase`**.
Bağlantı dizesi `appsettings.json` ve uygulama komut satırından okunmaz.
User-secrets yalnızca Development ortamında okunur; ortam değişkeni önceliklidir.

Windows PowerShell:

```powershell
$env:Storage__Provider = "Postgres"
dotnet run --launch-profile http
```

Mac terminali:

```sh
Storage__Provider=Postgres dotnet run --launch-profile http
```

DB seçilmiş ama bağlantı eksik/bozuk, sunucu ulaşılamaz veya şema eksikse
uygulama anlaşılır hatayla durur; sessizce Memory moduna dönmez.
`studio` şemasını Supabase Data API exposed schemas listesine eklemeyin.
Backend rolü tablo sahibi veya RLS bypass rolü değildir; yalnızca repository'nin
gerektirdiği okuma/yazma yetkilerine sahiptir. `anon`, `authenticated` ve
`service_role` için bu şemanın erişimi kaldırılır. React'e DB parolası,
bağlantı dizesi veya `service_role` anahtarı verilmez.

**Kalıcılığı gösterme:** Swagger ile POST `/api/members/createMember`, gövde
`{"name":"Kalici Ornek Uye"}` gönderin. Dönen `id` ile GET `/api/members/getMemberById/{id}`
okuyun. API'yi `Ctrl+C` ile kapatın, aynı Postgres ayarıyla yeniden başlatıp
aynı GET'i çağırın: kayıt durmalıdır. Seed'i yeniden çalıştırmak gerekmez.
Memory'ye dönmek için Windows'ta `$env:Storage__Provider="Memory"`, Mac'te
`Storage__Provider=Memory dotnet run --launch-profile http` kullanın.

## Aynı projede Render public sınıf demosu

Repo kökündeki çok aşamalı `Dockerfile`, .NET 10 ile derleyip ASP.NET runtime
imajında root olmayan kullanıcıyla çalıştırır. `PORT` okunur ve
`http://0.0.0.0:<PORT>` dinlenir. Varsayılan container portu `10000`.

Render'da ileride **New → Web Service → Docker** seçildiğinde:

| Ayar | Değer |
|---|---|
| Root Directory / Docker Build Context | `StudioManagement.csproj` bulunan repo kökü (`.`) |
| Dockerfile Path | `./Dockerfile` |
| Docker Command | Boş bırakın; Dockerfile ENTRYPOINT kullanılır |
| Health Check Path | `/api/dashboard/getDashboardSummary` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Storage__Provider` | `Memory` |
| `Demo__Public` | `true` |
| `PORT` | Render'ın verdiği değer; varsayılan `10000` |
| `AllowedHosts` | Dockerfile varsayılanı `*`; istenirse gerçek API hostname'i |
| `Cors__AllowedOrigins__0` | Gerçek React frontend origin'i, ör. `https://panel.example.com` |
| `Cors__AllowedOrigins__1` | Yalnızca gerekiyorsa ikinci frontend origin'i |

Origin'de path veya sonda `/` kullanmayın. İlk CORS girdisini değiştirince
varsayılan localhost girdisi de değiştirilir. CORS erişim yetkilendirmesi değildir.
Sunucu tarafında yalnızca şu iki sentetik okuma işlemi açıktır:

```text
GET /api/dashboard/getDashboardSummary
GET /api/sessions/getTodaySessions
```

Bu yollar için GET’e yönelik CORS preflight OPTIONS desteklenir. Üyeler, aidat, ücret,
diğer listeler, bütün yazma metotları ve Swagger public ortamda **404** döner.
Development dışındaki ortamlar, Render (`RENDER=true`) veya container her zaman
public sınırı uygular; `Demo__Public=false` bu sınırı kaldırmaz. Public + Postgres
seçimi başlangıçta reddedilir; public demo kalıcı/özel veritabanını okuyamaz.
Tam yönetici API'si yerel Development içindir.

Vite projesinde (bu teslim frontend dosyalarını değiştirmez):

```dotenv
VITE_API_URL=https://<servis-adiniz>.onrender.com
```

Vite'ı yeniden başlatın veya canlı frontend'i yeniden derleyin; `VITE_` ayarları
istemciye açıktır, yalnızca API adresini koyun. Yukarıdaki React fetch örneği
bu ayarı kullanır. Dağıtımdan sonra canlı GET doğrulaması:

```sh
curl https://<servis-adiniz>.onrender.com/api/dashboard/getDashboardSummary
curl https://<servis-adiniz>.onrender.com/api/sessions/getTodaySessions
```

İlk yanıt `{"rooms":3,"members":12,"trainers":4}` olmalı; ikinci yanıtta
`id,time,lesson,room,trainer` alanları görülmeli. `/api/members/getMembers` ise 404 dönmeli.
Bu teslim sırasında Render deploy veya canlı Supabase değişikliği yapılmadı.

Yerel container kontrolü (Docker kuruluysa):

```sh
docker build -t studio-management-api .
docker run --rm -p 5052:10000 -e Cors__AllowedOrigins__0=http://localhost:5173 studio-management-api
```

Container adresi `http://localhost:5052/api/dashboard/getDashboardSummary`; burada Swagger
kapalıdır. Yerel Swagger için en baştaki `dotnet run` komutunu kullanın.

## Sık takılınan yerler ve doğrulama

- `dotnet` bulunamıyor: runtime yerine **SDK 10** kurun, terminali yeniden açın.
- 5050 kullanımda: önce açık olan API'yi durdurun; aynı projeyi iki kez başlatmayın.
- Swagger 404: `--launch-profile http` ile Development ortamında çalıştırın.
- React ağ hatası: API'nin açık olduğunu, portu ve CORS origin'ini kontrol edin.
- 400: `title`, `detail` veya `errors` alanını okuyun. Saat `17.00`, tarih
  `yyyy-MM-dd`, dönem `yyyy-MM` olmalıdır. Para JSON sayısıdır: `725.50`;
  negatif değer, eksik alan, iki basamaktan fazla kuruş ve geçersiz seçim reddedilir.
- URL'deki bulunamayan kayıt 404; yazma gövdesindeki geçersiz seçim 400 döner.
- Oturum süresi, kapasite ve çakışma kuralları bu ders örneğinde modellenmedi.

Windows'ta API'yi temiz başlangıç verisiyle çalıştırdıktan sonra ikinci terminalde:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-api.ps1
```

Testi temiz Memory başlangıcında çalıştırın; bitince API'yi yeniden başlatın.
Postgres modunda aynı test kalıcı değişiklik yapar; yalnızca geçici test DB'si kullanın.
Mac'te PowerShell 7 kuruluysa `pwsh -File scripts/verify-api.ps1` kullanılabilir;
API'yi çalıştırmak için PowerShell gerekmez. Ek testler:

```powershell
# Docker ile geçici PostgreSQL 17 oluşturur, test edip kaldırır; Supabase'e bağlanmaz.
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-postgres.ps1
# Public container çalışırken (yukarıdaki localhost CORS ayarıyla):
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-public.ps1 -BaseUrl http://localhost:5052 -Origin http://localhost:5173
```

Test PostgreSQL'i yalnızca `127.0.0.1:55439` üzerinde geçici/parolasız açar;
bu test ayarı canlı kurulum için kullanılmaz. Test API portu `5053`.
Windows derlemesi, Memory/Postgres HTTP testleri, kalıcılık ve Linux Docker
public kontrolleri çalıştırıldı. macOS ve canlı Render/Supabase doğrulanmadı.
Sonuçlar: [TEST-RESULTS.md](TEST-RESULTS.md).

Kurulum referansları: [Render Web Services](https://render.com/docs/web-services),
[Supabase bağlantıları](https://supabase.com/docs/guides/database/connecting-to-postgres),
[Npgsql veri erişimi](https://www.npgsql.org/doc/basic-usage.html).

Swagger için [.NET 10 desteği bulunan Swashbuckle.AspNetCore](https://www.nuget.org/packages/Swashbuckle.AspNetCore/10.3.1)
kullanılır; paket sürümü ve bağımlılıklar kilitlidir.
