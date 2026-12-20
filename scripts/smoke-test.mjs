// (EKLENDİ) Yönergedeki zorunlu senaryoları çalışan API üzerinde uçtan uca sınar.
// Kullanım:  node scripts/smoke-test.mjs [http://localhost:5050]
// Not: Test kendi oluşturduğu kayıtları sonunda siler; yine de Postgres modunda yalnızca
// geliştirme veritabanında çalıştırın.
const base = (process.argv[2] || 'http://localhost:5050').replace(/\/$/, '');
let passed = 0;
let failed = 0;

async function call(method, path, body) {
  const response = await fetch(base + path, {
    method,
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = text; }
  return { status: response.status, data };
}
function check(condition, message, extra) {
  if (condition) { passed++; console.log(`PASS  ${message}`); }
  else { failed++; console.log(`FAIL  ${message}${extra !== undefined ? ' → ' + JSON.stringify(extra) : ''}`); }
}
const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Istanbul' }).format(new Date());
const period = today.slice(0, 7);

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

// Temizlik
check((await call('DELETE', `/api/dues/deleteDue/${b.data.id}/${period}`)).status === 204, 'Hatalı aidat kaydı silindi (204)');
check((await call('DELETE', `/api/sessions/deleteSession/${session.data.id}`)).status === 204, 'Oturum silindi (204)');
for (const id of [b.data.id, c.data.id]) await call('DELETE', `/api/members/deleteMember/${id}`);
await call('DELETE', `/api/rooms/deleteRoom/${room2.data.id}`);
await call('DELETE', `/api/trainers/deleteTrainer/${trainer.data.id}`);
await call('DELETE', `/api/lesson-types/deleteLessonType/${lesson.data.id}`);

console.log(`\n${passed} başarılı, ${failed} başarısız`);
process.exit(failed ? 1 : 0);
