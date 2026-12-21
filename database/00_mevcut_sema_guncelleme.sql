-- MEVCUT ŞEMA İÇİN GÜNCELLEME (studio şeması zaten kuruluysa bunu çalıştırın).
-- Sıra: önce 03_features.sql (yeni sütun/tablo/yetkiler), sonra örnek veri. Tekrar tekrar çalıştırılabilir;
-- var olan kayıtları silmez veya ezmez. Örnek aidatlar ödeme tarihiyle (paid_at) eklenir.

-- (EKLENDİ) Proje yönergesindeki zorunlu özellikler için şema güncellemesi.
-- Sıra: 01_schema.sql → 02_seed.sql → 03_features.sql  (Supabase SQL Editor, postgres rolü)
-- Tekrar çalıştırılabilir: var olan sütun / tablo / politika atlanır, veri silinmez.
BEGIN;

-- 1) Oturum kapasitesi: üye–oturum kaydında doluluk kontrolü için
ALTER TABLE studio.sessions ADD COLUMN IF NOT EXISTS capacity integer NOT NULL DEFAULT 10;
DO $$ BEGIN
    ALTER TABLE studio.sessions ADD CONSTRAINT sessions_capacity_check CHECK (capacity BETWEEN 1 AND 100);
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

-- 2) Ödeme tarihi: haftalık / aylık tahsilat ödeme anına göre hesaplanır
ALTER TABLE studio.membership_dues ADD COLUMN IF NOT EXISTS paid_at timestamptz;
UPDATE studio.membership_dues SET paid_at = now() WHERE is_paid AND paid_at IS NULL;
UPDATE studio.membership_dues SET paid_at = NULL WHERE NOT is_paid AND paid_at IS NOT NULL;
DO $$ BEGIN
    -- Ödenmiş kaydın tarihi olmak ZORUNDA, ödenmemişin tarihi olamaz (veri tutarlılığı).
    ALTER TABLE studio.membership_dues ADD CONSTRAINT membership_dues_paid_at_check CHECK (is_paid = (paid_at IS NOT NULL));
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

-- 3) Üye–oturum kayıtları (bir üyenin belirli bir derse/oturuma katılımı)
CREATE TABLE IF NOT EXISTS studio.session_bookings (
    session_id integer NOT NULL REFERENCES studio.sessions(id),
    member_id  integer NOT NULL REFERENCES studio.members(id),
    booked_at  timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (session_id, member_id)
);

-- 4) Rapor ve silme kontrollerini hızlandıran indeksler
CREATE INDEX IF NOT EXISTS session_bookings_member_idx ON studio.session_bookings(member_id);
CREATE INDEX IF NOT EXISTS sessions_trainer_date_idx ON studio.sessions(trainer_id, session_date);
CREATE INDEX IF NOT EXISTS sessions_lesson_type_idx ON studio.sessions(lesson_type_id);
CREATE INDEX IF NOT EXISTS enrollments_lesson_type_idx ON studio.enrollments(lesson_type_id);
CREATE INDEX IF NOT EXISTS membership_dues_paid_at_idx ON studio.membership_dues(paid_at) WHERE is_paid;
CREATE INDEX IF NOT EXISTS membership_dues_pending_idx ON studio.membership_dues(period) WHERE NOT is_paid;

-- 5) Not: salon / eğitmen / ders türü yabancı anahtarları ON DELETE RESTRICT (varsayılan) kalır.
--    API 409 ile anlaşılır mesaj verir; API atlanırsa bile veritabanı bağlı kaydı sildirmez.

-- 6) studio_backend rolünün yeni işlemler için en az yetkisi (rol 01_schema.sql ile oluşturuldu)
DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'studio_backend') THEN
        GRANT SELECT, INSERT, DELETE ON studio.session_bookings TO studio_backend;
        GRANT INSERT, DELETE ON studio.rooms TO studio_backend;
        GRANT UPDATE (name) ON studio.rooms TO studio_backend;
        GRANT INSERT, DELETE ON studio.trainers TO studio_backend;
        GRANT UPDATE (name, hourly_fee) ON studio.trainers TO studio_backend;
        GRANT INSERT, DELETE ON studio.lesson_types TO studio_backend;
        GRANT UPDATE (name) ON studio.lesson_types TO studio_backend;
        GRANT DELETE ON studio.sessions, studio.members, studio.membership_dues TO studio_backend;
        GRANT USAGE, SELECT ON SEQUENCE studio.rooms_id_seq, studio.trainers_id_seq, studio.lesson_types_id_seq TO studio_backend;
    END IF;
END $$;

-- 7) RLS: yeni tablo da yalnızca backend rolüne açık; Data API rollerine (anon/authenticated) kapalı
ALTER TABLE studio.session_bookings ENABLE ROW LEVEL SECURITY;
ALTER TABLE studio.session_bookings FORCE ROW LEVEL SECURITY;
DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'studio_backend')
       AND NOT EXISTS (SELECT 1 FROM pg_policies WHERE schemaname = 'studio' AND tablename = 'session_bookings' AND policyname = 'backend_access') THEN
        CREATE POLICY backend_access ON studio.session_bookings FOR ALL TO studio_backend USING (true) WITH CHECK (true);
    END IF;
END $$;
DO $$
DECLARE api_role text;
BEGIN
    FOREACH api_role IN ARRAY ARRAY['anon','authenticated','service_role'] LOOP
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = api_role) THEN
            EXECUTE format('REVOKE ALL ON studio.session_bookings FROM %I', api_role);
        END IF;
    END LOOP;
END $$;

-- 8) Örnek veri: bugünkü iki oturuma birkaç üye kaydı (yalnızca tablo boşsa)
INSERT INTO studio.session_bookings (session_id, member_id)
SELECT s.id, m.id FROM (VALUES (1, 1), (1, 4), (2, 2)) AS v(session_id, member_id)
JOIN studio.sessions s ON s.id = v.session_id
JOIN studio.members m ON m.id = v.member_id
WHERE NOT EXISTS (SELECT 1 FROM studio.session_bookings)
ON CONFLICT DO NOTHING;

COMMIT;


-- Örnek veri (02_seed.sql; aidat satırı paid_at ile)
-- İlk ekranda görülebilecek ders, salon, eğitmen ve üye örneklerini ekler.
-- Yalnızca sentetik örnek veri. SQL Editor'da yönetici olarak, 01_schema.sql sonrası çalıştırın.
-- Tekrar çalıştırmak mevcut kayıtları güncellemez/silmez ve tarihlerini kaydırmaz.
BEGIN;
INSERT INTO studio.rooms (id, name) VALUES (1, 'Salon 1'), (2, 'Salon 2'), (3, 'Salon 3') ON CONFLICT DO NOTHING;
INSERT INTO studio.trainers (id, name, hourly_fee) VALUES
    (1, 'Ece', 600), (2, 'Deniz', 550), (3, 'Ada', 650), (4, 'Can', 500) ON CONFLICT DO NOTHING;
INSERT INTO studio.lesson_types (id, name) VALUES (1, 'Reformer'), (2, 'Mat Pilates'), (3, 'Yoga') ON CONFLICT DO NOTHING;
INSERT INTO studio.members (id, name, monthly_fee)
    SELECT id, 'Örnek Üye ' || lpad(id::text, 2, '0'), 1800 FROM generate_series(1, 12) AS id ON CONFLICT DO NOTHING;
INSERT INTO studio.enrollments (member_id, lesson_type_id)
    SELECT id, (id - 1) % 3 + 1 FROM generate_series(1, 12) AS id ON CONFLICT DO NOTHING;
INSERT INTO studio.sessions (id, session_date, start_time, lesson_type_id, room_id, trainer_id) VALUES
    (1, (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date, '17:00', 1, 1, 1),
    (2, (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date, '18:00', 2, 2, 2),
    (3, (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date + 1, '10:00', 3, 3, 3),
    (4, (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date - 1, '16:00', 1, 1, 4) ON CONFLICT DO NOTHING;
INSERT INTO studio.membership_dues (member_id, period, amount, is_paid, paid_at) VALUES
    (1, to_char(CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul', 'YYYY-MM'), 1800, true, now()),
    (2, to_char(CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul', 'YYYY-MM'), 1800, false, NULL) ON CONFLICT DO NOTHING;

-- Açık kimliklerle seed sonrası yeni kayıtların kimlikleri çakışmaz; tekrar çalıştırma sequence'i geriye almaz.
SELECT setval('studio.rooms_id_seq', greatest((SELECT max(id) FROM studio.rooms), (SELECT last_value FROM studio.rooms_id_seq)));
SELECT setval('studio.trainers_id_seq', greatest((SELECT max(id) FROM studio.trainers), (SELECT last_value FROM studio.trainers_id_seq)));
SELECT setval('studio.lesson_types_id_seq', greatest((SELECT max(id) FROM studio.lesson_types), (SELECT last_value FROM studio.lesson_types_id_seq)));
SELECT setval('studio.sessions_id_seq', greatest((SELECT max(id) FROM studio.sessions), (SELECT last_value FROM studio.sessions_id_seq)));
SELECT setval('studio.members_id_seq', greatest((SELECT max(id) FROM studio.members), (SELECT last_value FROM studio.members_id_seq)));
COMMIT;


-- Örnek oturum kayıtları (seed sonrası; tablo boşsa)
BEGIN;
-- 8) Örnek veri: bugünkü iki oturuma birkaç üye kaydı (yalnızca tablo boşsa)
INSERT INTO studio.session_bookings (session_id, member_id)
SELECT s.id, m.id FROM (VALUES (1, 1), (1, 4), (2, 2)) AS v(session_id, member_id)
JOIN studio.sessions s ON s.id = v.session_id
JOIN studio.members m ON m.id = v.member_id
WHERE NOT EXISTS (SELECT 1 FROM studio.session_bookings)
ON CONFLICT DO NOTHING;

COMMIT;
