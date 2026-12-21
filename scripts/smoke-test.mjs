// (EKLENDİ) Yönergedeki zorunlu senaryoları ve Denge Studio platform kurallarını çalışan API üzerinde uçtan uca sınar.
// Kullanım:  node scripts/smoke-test.mjs [http://localhost:5050]
// Yönetici hesabı: hiç yönetici yoksa (bellek modu) test, rastgele şifreli geçici bir yönetici kurar.
// Yönetici varsa STUDIO_ADMIN_USER ve STUDIO_ADMIN_PASSWORD ortam değişkenleri gerekir.
// Not: Test kendi oluşturduğu kayıtları sonunda siler; Postgres modunda yalnızca geliştirme veritabanında çalıştırın.
import { randomBytes } from 'node:crypto';
const base = (process.argv[2] || 'http://localhost:5050').replace(/\/$/, '');
let passed = 0;
let failed = 0;

// Her "istemci" kendi çerezini taşır: yönetici, üye ve oturumsuz ziyaretçi ayrı tarayıcılar gibi davranır.
function client() {
  let cookie = '';
  return async function call(method, path, body) {
    const response = await fetch(base + path, {
      method,
      headers: { ...(body === undefined ? {} : { 'Content-Type': 'application/json' }), ...(cookie ? { Cookie: cookie } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const setCookie = response.headers.getSetCookie?.() ?? [];
    for (const line of setCookie) {
      const pair = line.split(';')[0];
      cookie = pair.endsWith('=') || /expires=Thu, 01 Jan 1970/i.test(line) ? '' : pair;
    }
    return read(response);
  };
}
async function read(response) {
  const text = await response.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = text; }
  return { status: response.status, data };
}
const call = client();          // yönetici
const guest = client();         // oturumsuz ziyaretçi
const memberCall = client();    // üye
const memberCall2 = client();   // ikinci üye
const secret = () => randomBytes(9).toString('base64url') + '7a';
function check(condition, message, extra) {
  if (condition) { passed++; console.log(`PASS  ${message}`); }
  else { failed++; console.log(`FAIL  ${message}${extra !== undefined ? ' → ' + JSON.stringify(extra) : ''}`); }
}
const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Istanbul' }).format(new Date());
const period = today.slice(0, 7);

// 0) Yetkilendirme: oturum olmadan yönetici uçları kapalı
check((await guest('GET', '/api/members/getMembers')).status === 401, 'Oturum yokken yönetici ucu → 401');
const setup = (await guest('GET', '/api/auth/getSetupStatus')).data;
if (setup?.needsSetup) {
  const login = await call('POST', '/api/auth/setupAdmin', { username: 'test.yonetici', fullName: 'Test Yönetici', password: secret() });
  check(login.status === 200 && login.data.role === 'Admin', 'İlk yönetici kuruldu ve giriş yapıldı', login.data);
} else {
  if (!process.env.STUDIO_ADMIN_USER || !process.env.STUDIO_ADMIN_PASSWORD) {
    console.log('Yönetici hesabı var: STUDIO_ADMIN_USER ve STUDIO_ADMIN_PASSWORD ortam değişkenlerini verin.');
    process.exit(2);
  }
  const login = await call('POST', '/api/auth/adminLogin', { username: process.env.STUDIO_ADMIN_USER, password: process.env.STUDIO_ADMIN_PASSWORD });
  check(login.status === 200 && login.data.role === 'Admin', 'Yönetici girişi', login.status);
}
check((await guest('POST', '/api/auth/adminLogin', { username: 'yok-boyle-biri', password: 'yanlis123' })).status === 401, 'Hatalı yönetici girişi → 401');
check((await call('GET', '/api/auth/me')).data?.role === 'Admin', 'Oturum sahibi yönetici (GET me)');

// 1) Üyeler: aynı adlı iki üyeden yalnızca seçilen silinir
const a = await call('POST', '/api/members/createMember', { name: 'Test İkiz Üye' });
const b = await call('POST', '/api/members/createMember', { name: 'Test İkiz Üye' });
check(a.status === 201 && b.status === 201, 'Aynı adlı iki üye eklendi (201)');
const del = await call('DELETE', `/api/members/deleteMember/${a.data.id}`);
check(del.status === 204, 'DELETE deleteMember → 204', del);
const list = (await call('GET', '/api/members/getMembers')).data;
check(!list.some((m) => m.id === a.data.id) && list.some((m) => m.id === b.data.id), 'Yalnızca seçilen kimlik silindi, aynı adlı diğer üye duruyor');
check((await call('GET', `/api/members/getMemberById/${a.data.id}`)).status === 404, 'Silinen üye tekrar okunamıyor (404)');

// 6) Doğrulama: boş ad hem DTO hem servis tarafından reddedilir
const empty = await call('POST', '/api/members/createMember', { name: '   ' });
check(empty.status === 400, 'Boş üye adı → 400', empty.data);
check((await call('POST', '/api/rooms/createRoom', { name: '' })).status === 400, 'Boş salon adı → 400');
check((await call('POST', '/api/trainers/createTrainer', { name: 'Test Eğitmen', hourlyFee: -1 })).status === 400, 'Negatif eğitmen ücreti → 400');

// 2) Salon / eğitmen / ders türü CRUD + bağlı oturum koruması
const room = await call('POST', '/api/rooms/createRoom', { name: 'Test Salonu ' + Date.now() });
const room2 = await call('POST', '/api/rooms/createRoom', { name: 'Test Yedek Salon ' + Date.now() });
const trainer = await call('POST', '/api/trainers/createTrainer', { name: 'Test Eğitmen', hourlyFee: 500 });
const lesson = await call('POST', '/api/lesson-types/createLessonType', { name: 'Test Ders ' + Date.now() });
check(room.status === 201 && trainer.status === 201 && lesson.status === 201, 'Salon, eğitmen ve ders türü eklendi');
check((await call('PUT', `/api/trainers/updateTrainer/${trainer.data.id}`, { name: 'Test Eğitmen 2', hourlyFee: 650 })).data?.hourlyFee === 650, 'Eğitmen ücreti güncellendi');
const session = await call('POST', '/api/sessions/createSession', { date: today, time: '21.30', lessonTypeId: lesson.data.id, roomId: room.data.id, trainerId: trainer.data.id, capacity: 1 });
check(session.status === 201 && session.data.capacity === 1, 'Oturum eklendi (kapasite 1)', session.data);
const blocked = await call('DELETE', `/api/rooms/deleteRoom/${room.data.id}`);
check(blocked.status === 409, 'Oturumu olan salon silinemiyor → 409', blocked.data);
console.log('      mesaj:', blocked.data?.detail);
check((await call('DELETE', `/api/trainers/deleteTrainer/${trainer.data.id}`)).status === 409, 'Oturumu olan eğitmen silinemiyor → 409');
check((await call('DELETE', `/api/lesson-types/deleteLessonType/${lesson.data.id}`)).status === 409, 'Oturumda kullanılan ders türü silinemiyor → 409');

// 3) Üye–oturum kaydı: yanlış kayıt silinir, üye ve oturum korunur
const add = await call('POST', `/api/sessions/addSessionMember/${session.data.id}`, { memberId: b.data.id });
check(add.status === 200 && add.data.bookedCount === 1, 'Üye oturuma kaydedildi');
const full = await call('POST', `/api/sessions/addSessionMember/${session.data.id}`, { memberId: 1 });
check(full.status === 409, 'Kapasite dolunca yeni kayıt → 409', full.data);
check((await call('DELETE', `/api/sessions/removeSessionMember/${session.data.id}/${b.data.id}`)).status === 204, 'Yanlış üye–oturum kaydı kaldırıldı (204)');
check((await call('GET', `/api/members/getMemberById/${b.data.id}`)).status === 200 && (await call('GET', `/api/sessions/getSessionById/${session.data.id}`)).status === 200, 'Üye ve oturum korunuyor');

// Oturum taşıma → salon silme
const move = await call('PUT', `/api/rooms/moveRoomSessions/${room.data.id}`, { targetRoomId: room2.data.id });
check(move.status === 200 && move.data.movedSessions === 1, 'Oturum başka salona taşındı', move.data);
check((await call('DELETE', `/api/rooms/deleteRoom/${room.data.id}`)).status === 204, 'Oturumu taşınan salon silindi (204)');

// 4) Aidat: ekle, durum değiştir, sil
const before = (await call('GET', `/api/reports/getFinanceReport?date=${today}`)).data;
const d1 = await call('POST', '/api/dues/createDue', { memberId: b.data.id, period, amount: 1000, isPaid: false });
const dup = await call('POST', '/api/dues/createDue', { memberId: b.data.id, period, amount: 1000, isPaid: false });
check(d1.status === 201 && dup.status === 409, 'Aidat eklendi; aynı dönem ikinci kayıt → 409');
const c = await call('POST', '/api/members/createMember', { name: 'Test Aidat Üyesi' });
await call('POST', '/api/dues/createDue', { memberId: c.data.id, period, amount: 1000, isPaid: false });
const paid = await call('PATCH', `/api/dues/updateDueStatus/${b.data.id}/${period}`, { isPaid: true });
check(paid.status === 200 && paid.data.isPaid && paid.data.paidAt, 'Aidat ödendi yapıldı; ödeme tarihi yazıldı');

// 5) Rapor: biri ödenmiş biri bekleyen 2 × 1.000 TL → tahsilat +1.000, bekleyen +1.000
const after = (await call('GET', `/api/reports/getFinanceReport?date=${today}`)).data;
check(after.month.collected - before.month.collected === 1000, `Aylık tahsilat +1.000 TL (${before.month.collected} → ${after.month.collected})`);
check(after.week.collected - before.week.collected === 1000, `Haftalık tahsilat +1.000 TL (${before.week.collected} → ${after.week.collected})`);
check(after.month.pending - before.month.pending === 1000, `Bekleyen aidat +1.000 TL, tahsilata eklenmedi (${before.month.pending} → ${after.month.pending})`);
check(Array.isArray(after.trend) && after.trend.length === 6, 'Son 6 aylık eğilim döndü');

// 7) Denge Studio: üye girişi, rol ayrımı, rezervasyon kuralları, bekleme listesi, ders hakkı
const tomorrow = new Date(Date.now() + 86400000).toLocaleDateString('en-CA', { timeZone: 'Europe/Istanbul' });
const pw1 = secret(), pw2 = secret();
const m1 = await call('POST', '/api/member-profiles/createMember', { name: 'Test Pilates Üyesi', password: pw1, lessonCredits: 2, isActive: true, phone: '' });
const m2 = await call('POST', '/api/member-profiles/createMember', { name: 'Test Bekleyen Üye', password: pw2, isActive: true });
check(m1.status === 201 && m2.status === 201 && m1.data.lessonCredits === 2 && m2.data.lessonCredits === null, 'Profilli iki üye eklendi (2 ders hakkı / sınırsız)', m1.data);
check((await call('POST', '/api/member-profiles/createMember', { name: 'Şifresiz Üye' })).status === 400, 'Şifresiz yeni üye → 400');
check((await memberCall('POST', '/api/auth/memberLogin', { name: 'Test Pilates Üyesi', password: 'yanlis-sifre1' })).status === 401, 'Hatalı üye şifresi → 401');
const ml = await memberCall('POST', '/api/auth/memberLogin', { name: 'test pilates üyesi', password: pw1 });
check(ml.status === 200 && ml.data.role === 'Member' && ml.data.id === m1.data.id, 'Üye girişi (ad + şifre, büyük/küçük harf duyarsız)', ml.data);
await memberCall2('POST', '/api/auth/memberLogin', { name: 'Test Bekleyen Üye', password: pw2 });
check((await memberCall('GET', '/api/members/getMembers')).status === 403, 'Üye yönetici ucuna erişemez → 403');
check((await memberCall('GET', `/api/member-profiles/getProfile/${m2.data.id}`)).status === 403, 'Üye başka üyenin profilini okuyamaz → 403');
check((await call('GET', '/api/me/getSummary')).status === 403, 'Yönetici üye paneli ucunu çağıramaz → 403');
const summary = await memberCall('GET', '/api/me/getSummary');
check(summary.status === 200 && summary.data.name === 'Test Pilates Üyesi' && summary.data.lessonCredits === 2, 'Üye paneli yalnızca kendi verisini döndürür', summary.data);

const mk = (time, capacity) => call('POST', '/api/sessions/createSession', { date: tomorrow, time, lessonTypeId: lesson.data.id, roomId: room2.data.id, trainerId: trainer.data.id, capacity });
const s1 = await mk('08.00', 1), s2 = await mk('08.30', 5), s3 = await mk('12.00', 5);
check(s1.status === 201 && s2.status === 201 && s3.status === 201, 'Yarın için 3 oturum eklendi');
check((await memberCall('POST', `/api/me/bookSession/${s1.data.id}`)).data?.myStatus === 'booked', 'Üye derse rezervasyon yaptı');
const clash = await memberCall('POST', `/api/me/bookSession/${s2.data.id}`);
check(clash.status === 409, 'Aynı saat aralığında ikinci ders → 409', clash.data?.detail);
const fullBook = await memberCall2('POST', `/api/me/bookSession/${s1.data.id}`);
check(fullBook.status === 409, 'Kontenjan dolu → 409 (bekleme listesi önerilir)', fullBook.data?.detail);
const wait = await memberCall2('POST', `/api/me/joinWaitlist/${s1.data.id}`);
check(wait.status === 200 && wait.data.myStatus === 'waitlisted' && wait.data.waitlistPosition === 1, 'Bekleme listesine 1. sıradan girildi', wait.data);
check((await call('GET', `/api/sessions/getWaitlist/${s1.data.id}`)).data?.length === 1, 'Yönetici bekleme listesini görüyor');
check((await call('GET', `/api/member-profiles/getProfile/${m1.data.id}`)).data?.profile.lessonCredits === 1, 'Rezervasyon 1 ders hakkı düşürdü');
check((await memberCall('DELETE', `/api/me/cancelBooking/${s1.data.id}`)).status === 204, 'Üye rezervasyonunu iptal etti (204)');
const promoted = (await call('GET', `/api/sessions/getSessionMembers/${s1.data.id}`)).data;
check(promoted.members.length === 1 && promoted.members[0].id === m2.data.id, 'Boşalan yere bekleme listesindeki üye otomatik alındı', promoted);
check((await memberCall2('GET', '/api/me/getNotifications')).data?.some((n) => n.kind === 'rezervasyon'), 'Derse alınan üyeye bildirim gitti');
check((await call('GET', `/api/member-profiles/getProfile/${m1.data.id}`)).data?.profile.lessonCredits === 2, 'İptalde ders hakkı iade edildi');
await call('PUT', `/api/member-profiles/updateProfile/${m1.data.id}`, { name: 'Test Pilates Üyesi', isActive: true, lessonCredits: 0 });
check((await memberCall('POST', `/api/me/bookSession/${s3.data.id}`)).status === 409, 'Ders hakkı bitince rezervasyon → 409');
await call('PATCH', `/api/member-profiles/setActive/${m1.data.id}`, { isActive: false });
check((await call('POST', `/api/sessions/addSessionMember/${s3.data.id}`, { memberId: m1.data.id })).status === 409, 'Pasif üye derse kaydedilemez → 409');
check((await memberCall('GET', '/api/me/getBookings')).status === 200 && (await memberCall('GET', '/api/me/getJourney')).data?.badges?.length === 6, 'Üye: rezervasyonlarım ve Hafıza Haritası (6 rozet)');
const goal = await call('POST', `/api/journey/addGoal/${m1.data.id}`, { title: 'Core gücünü artır', targetLessons: 5 });
const note = await call('POST', `/api/journey/addNote/${m1.data.id}`, { trainerId: trainer.data.id, note: 'Nefes ve duruş çok iyi gelişiyor.' });
const map = (await memberCall('GET', '/api/me/getJourney')).data;
check(goal.status === 200 && note.status === 200 && map?.notes?.length === 1, 'Hedef ve eğitmen notu üyenin haritasında görünüyor');
check(map?.weekly?.length === 8 && Array.isArray(map?.milestones) && 'firstLesson' in map && map?.nextMilestone?.previous >= 0, 'Haritada ilk ders, kilometre taşları ve 8 haftalık etkinlik var');
const radar = await call('GET', '/api/radar/getRadar');
check(radar.status === 200 && Array.isArray(radar.data.inactive), 'Devamlılık Radarı çalışıyor');
const remind = await call('POST', '/api/radar/sendReminders', { memberIds: [m1.data.id], title: 'Sizi özledik', message: 'Haftalık programdan size uygun bir ders seçebilirsiniz.' });
check(remind.status === 200 && remind.data.sent === 1, 'Radar hatırlatması gönderildi', remind.data);
const old = new Date(Date.now() - 62 * 86400000).toLocaleDateString('en-CA', { timeZone: 'Europe/Istanbul' }).slice(0, 7);
await call('POST', '/api/dues/createDue', { memberId: m1.data.id, period: old, amount: 900, isPaid: false });
check((await call('GET', `/api/dues/getDues?status=overdue&memberId=${m1.data.id}`)).data?.[0]?.status === 'overdue', 'Son ödeme günü geçen aidat "gecikti"');
const paidCard = await call('PATCH', `/api/dues/updateDueStatus/${m1.data.id}/${old}`, { isPaid: true, paymentMethod: 'kart' });
check(paidCard.data?.status === 'paid' && paidCard.data?.paymentMethod === 'kart', 'Aidat kartla ödendi');
check((await call('GET', '/api/overview/getOverview')).status === 200 && (await call('POST', '/api/notifications/runReminders')).status === 200, 'Genel bakış ve otomatik hatırlatma uçları');
const settingsNow = (await call('GET', '/api/settings/getSettings')).data;
check((await call('PUT', '/api/settings/updateSettings', { ...settingsNow, dueDay: 40 })).status === 400 && (await call('PUT', '/api/settings/updateSettings', settingsNow)).status === 200, 'Ayarlar doğrulanıyor ve kaydediliyor');
await memberCall('POST', '/api/auth/logout');
check((await memberCall('GET', '/api/me/getSummary')).status === 401, 'Çıkış sonrası üye paneli → 401');
for (const s of [s1, s2, s3]) await call('DELETE', `/api/sessions/deleteSession/${s.data.id}`);
for (const m of [m1, m2]) await call('DELETE', `/api/members/deleteMember/${m.data.id}`);
check((await memberCall2('GET', '/api/me/getSummary')).status === 401, 'Silinen üyenin oturumu anında geçersiz');

// Temizlik
check((await call('DELETE', `/api/dues/deleteDue/${b.data.id}/${period}`)).status === 204, 'Hatalı aidat kaydı silindi (204)');
check((await call('DELETE', `/api/sessions/deleteSession/${session.data.id}`)).status === 204, 'Oturum silindi (204)');
for (const id of [b.data.id, c.data.id]) await call('DELETE', `/api/members/deleteMember/${id}`);
await call('DELETE', `/api/rooms/deleteRoom/${room2.data.id}`);
await call('DELETE', `/api/trainers/deleteTrainer/${trainer.data.id}`);
await call('DELETE', `/api/lesson-types/deleteLessonType/${lesson.data.id}`);

console.log(`\n${passed} başarılı, ${failed} başarısız`);
process.exit(failed ? 1 : 0);
