using Npgsql;
using StudioManagement.Models;

namespace StudioManagement.Repositories;

// (EKLENDİ) Platform verilerini PostgreSQL'de (Supabase) saklar. Tüm sorgular parametrelidir.
// Rezervasyon gibi birden çok kuralı olan işlemler tek transaction ve satır kilidi (FOR UPDATE) içinde yapılır.
public class PostgresPlatformRepository(NpgsqlDataSource dataSource) : IPlatformRepository
{
    // ---------------- Yönetici hesapları ----------------
    private const string AdminColumns = "id, username, full_name, email, password_hash, reset_code_hash, reset_expires_at, reset_attempts";

    public int CountAdmins() => (int)Scalar<long>("SELECT count(*) FROM studio.admin_users");

    public AdminUser? FindAdmin(string usernameOrEmail) => Query($"""
        SELECT {AdminColumns} FROM studio.admin_users
        WHERE username = lower(@key) OR lower(email) = lower(@key) LIMIT 1
        """, ReadAdmin, ("key", usernameOrEmail.Trim())).SingleOrDefault();

    public AdminUser? GetAdmin(int id) => Query($"SELECT {AdminColumns} FROM studio.admin_users WHERE id = @id",
        ReadAdmin, ("id", id)).SingleOrDefault();

    public AdminUser AddAdmin(string username, string fullName, string? email, string passwordHash) => Query($"""
        INSERT INTO studio.admin_users (username, full_name, email, password_hash)
        VALUES (@username, @name, @email, @hash) RETURNING {AdminColumns}
        """, ReadAdmin, ("username", username), ("name", fullName), ("email", Db(email)), ("hash", passwordHash)).Single();

    public void UpdateAdminPassword(int id, string passwordHash) => Execute("""
        UPDATE studio.admin_users SET password_hash = @hash, reset_code_hash = NULL, reset_expires_at = NULL, reset_attempts = 0
        WHERE id = @id
        """, ("hash", passwordHash), ("id", id));

    public void SetAdminResetCode(int id, string? codeHash, DateTimeOffset? expiresAt, int attempts) => Execute("""
        UPDATE studio.admin_users SET reset_code_hash = @code, reset_expires_at = @expires, reset_attempts = @attempts WHERE id = @id
        """, ("code", Db(codeHash)), ("expires", Db(expiresAt?.ToUniversalTime())), ("attempts", attempts), ("id", id));

    // ---------------- Üyelik profili ----------------
    private const string ProfileColumns = "member_id, email, phone, is_active, membership_start, membership_end, lesson_credits, password_hash, created_at";

    public MemberProfile GetProfile(int memberId) => Query($"SELECT {ProfileColumns} FROM studio.member_profiles WHERE member_id = @id",
        ReadProfile, ("id", memberId)).SingleOrDefault() ?? DefaultProfile(memberId);

    public IReadOnlyList<MemberProfile> GetProfiles() => Query($"SELECT {ProfileColumns} FROM studio.member_profiles ORDER BY member_id", ReadProfile);

    public void SaveProfile(MemberProfile p) => Execute("""
        INSERT INTO studio.member_profiles (member_id, email, phone, is_active, membership_start, membership_end, lesson_credits)
        VALUES (@id, @email, @phone, @active, @start, @end, @credits)
        ON CONFLICT (member_id) DO UPDATE SET email = EXCLUDED.email, phone = EXCLUDED.phone, is_active = EXCLUDED.is_active,
            membership_start = EXCLUDED.membership_start, membership_end = EXCLUDED.membership_end, lesson_credits = EXCLUDED.lesson_credits
        """, ("id", p.MemberId), ("email", Db(p.Email)), ("phone", Db(p.Phone)), ("active", p.IsActive),
        ("start", Db(p.MembershipStart)), ("end", Db(p.MembershipEnd)), ("credits", Db(p.LessonCredits)));

    public void SetMemberPassword(int memberId, string passwordHash) => Execute("""
        INSERT INTO studio.member_profiles (member_id, password_hash) VALUES (@id, @hash)
        ON CONFLICT (member_id) DO UPDATE SET password_hash = EXCLUDED.password_hash
        """, ("id", memberId), ("hash", passwordHash));

    // Postgres'te bağlı tablolar ON DELETE CASCADE ile üye silinince kendiliğinden temizlenir.
    public void DeleteMemberData(int memberId) { }

    // ---------------- Rezervasyon ----------------
    public ReserveResult TryReserve(int sessionId, int memberId)
    {
        var result = ReserveResult.Booked;
        InTransaction((connection, transaction) =>
        {
            // 1) Oturum satırı kilitlenir: aynı anda gelen iki rezervasyon kapasiteyi aşamaz.
            using var lockSession = Command(connection, transaction,
                "SELECT capacity, session_date, start_time FROM studio.sessions WHERE id = @id FOR UPDATE", ("id", sessionId));
            int capacity; DateOnly date; TimeOnly time;
            using (var reader = lockSession.ExecuteReader())
            {
                if (!reader.Read()) { result = ReserveResult.SessionNotFound; return; }
                capacity = reader.GetInt32(0); date = reader.GetFieldValue<DateOnly>(1); time = reader.GetFieldValue<TimeOnly>(2);
            }
            // 2) Mükerrer kayıt
            if (Exists(connection, transaction, "SELECT 1 FROM studio.session_bookings WHERE session_id = @s AND member_id = @m",
                    ("s", sessionId), ("m", memberId))) { result = ReserveResult.AlreadyBooked; return; }
            // 3) Aynı saat aralığında başka ders (dersler 60 dakika kabul edilir)
            if (Exists(connection, transaction, """
                    SELECT 1 FROM studio.session_bookings b JOIN studio.sessions s ON s.id = b.session_id
                    WHERE b.member_id = @m AND s.session_date = @d AND abs(extract(epoch FROM (s.start_time - @t))) < 3600
                    """, ("m", memberId), ("d", date), ("t", time))) { result = ReserveResult.TimeConflict; return; }
            // 4) Kontenjan
            using (var count = Command(connection, transaction, "SELECT count(*) FROM studio.session_bookings WHERE session_id = @s", ("s", sessionId)))
                if ((long)count.ExecuteScalar()! >= capacity) { result = ReserveResult.Full; return; }
            // 5) Ders hakkı (NULL = sınırsız paket)
            using (var credits = Command(connection, transaction,
                       "SELECT lesson_credits FROM studio.member_profiles WHERE member_id = @m FOR UPDATE", ("m", memberId)))
            {
                var value = credits.ExecuteScalar();
                if (value is int left)
                {
                    if (left <= 0) { result = ReserveResult.NoCredit; return; }
                    Exec(connection, transaction, "UPDATE studio.member_profiles SET lesson_credits = lesson_credits - 1 WHERE member_id = @m", ("m", memberId));
                }
            }
            Exec(connection, transaction, "INSERT INTO studio.session_bookings (session_id, member_id) VALUES (@s, @m)", ("s", sessionId), ("m", memberId));
            Exec(connection, transaction, "DELETE FROM studio.session_waitlist WHERE session_id = @s AND member_id = @m", ("s", sessionId), ("m", memberId));
        });
        return result;
    }

    public bool ReleaseReservation(int sessionId, int memberId, bool byMember, bool refund)
    {
        var removed = false;
        InTransaction((connection, transaction) =>
        {
            removed = Exec(connection, transaction, "DELETE FROM studio.session_bookings WHERE session_id = @s AND member_id = @m",
                ("s", sessionId), ("m", memberId)) > 0;
            if (!removed) return;
            Exec(connection, transaction, "INSERT INTO studio.booking_cancellations (session_id, member_id, by_member) VALUES (@s, @m, @by)",
                ("s", sessionId), ("m", memberId), ("by", byMember));
            if (refund)
                Exec(connection, transaction, """
                    UPDATE studio.member_profiles SET lesson_credits = least(lesson_credits + 1, 1000)
                    WHERE member_id = @m AND lesson_credits IS NOT NULL
                    """, ("m", memberId));
        });
        return removed;
    }

    public IReadOnlyList<BookingRecord> GetMemberBookings(int memberId) => Query("""
        SELECT b.session_id, b.member_id, s.session_date, s.start_time, s.lesson_type_id, s.room_id, s.trainer_id, b.booked_at, b.attended
        FROM studio.session_bookings b JOIN studio.sessions s ON s.id = b.session_id
        WHERE b.member_id = @m ORDER BY s.session_date, s.start_time
        """, row => new BookingRecord(row.GetInt32(0), row.GetInt32(1), row.GetFieldValue<DateOnly>(2), row.GetFieldValue<TimeOnly>(3),
            row.GetInt32(4), row.GetInt32(5), row.GetInt32(6), row.GetFieldValue<DateTimeOffset>(7), NullableBool(row, 8)), ("m", memberId));

    public IReadOnlyDictionary<int, bool?> GetAttendance(int sessionId) => Query(
        "SELECT member_id, attended FROM studio.session_bookings WHERE session_id = @s",
        row => (Id: row.GetInt32(0), Attended: NullableBool(row, 1)), ("s", sessionId)).ToDictionary(x => x.Id, x => x.Attended);

    public bool SetAttendance(int sessionId, int memberId, bool? attended) => Execute(
        "UPDATE studio.session_bookings SET attended = @a WHERE session_id = @s AND member_id = @m",
        ("a", Db(attended)), ("s", sessionId), ("m", memberId)) > 0;

    // Radar için tek sorgu: son katılım, toplam katılım ve belirli tarihten beri üyenin kendi iptalleri.
    public IReadOnlyList<MemberActivity> GetMemberActivity(DateTime nowLocal, DateTimeOffset cancellationsSince) => Query("""
        SELECT m.id,
               max(s.session_date) FILTER (WHERE b.attended IS DISTINCT FROM false AND (s.session_date + s.start_time) <= @now),
               count(b.session_id) FILTER (WHERE b.attended IS DISTINCT FROM false AND (s.session_date + s.start_time) <= @now),
               (SELECT count(*) FROM studio.booking_cancellations c WHERE c.member_id = m.id AND c.by_member AND c.cancelled_at >= @since)
        FROM studio.members m
        LEFT JOIN studio.session_bookings b ON b.member_id = m.id
        LEFT JOIN studio.sessions s ON s.id = b.session_id
        GROUP BY m.id ORDER BY m.id
        """, row => new MemberActivity(row.GetInt32(0), row.IsDBNull(1) ? null : row.GetFieldValue<DateOnly>(1),
            (int)row.GetInt64(2), (int)row.GetInt64(3)),
        ("now", DateTime.SpecifyKind(nowLocal, DateTimeKind.Unspecified)), ("since", cancellationsSince.ToUniversalTime()));

    public void RefundCredit(int memberId) => Execute("""
        UPDATE studio.member_profiles SET lesson_credits = least(lesson_credits + 1, 1000)
        WHERE member_id = @m AND lesson_credits IS NOT NULL
        """, ("m", memberId));

    // ---------------- Bekleme listesi ----------------
    public IReadOnlyList<WaitlistEntry> GetWaitlist(int sessionId) => Query(
        "SELECT session_id, member_id, joined_at FROM studio.session_waitlist WHERE session_id = @s ORDER BY joined_at, member_id",
        ReadWaitlist, ("s", sessionId));

    public IReadOnlyList<WaitlistEntry> GetMemberWaitlist(int memberId) => Query(
        "SELECT session_id, member_id, joined_at FROM studio.session_waitlist WHERE member_id = @m ORDER BY joined_at",
        ReadWaitlist, ("m", memberId));

    public IReadOnlyList<WaitlistEntry> GetUpcomingWaitlist(DateOnly from) => Query("""
        SELECT w.session_id, w.member_id, w.joined_at FROM studio.session_waitlist w
        JOIN studio.sessions s ON s.id = w.session_id WHERE s.session_date >= @from
        ORDER BY s.session_date, s.start_time, w.joined_at
        """, ReadWaitlist, ("from", from));

    public bool AddToWaitlist(int sessionId, int memberId) => Execute(
        "INSERT INTO studio.session_waitlist (session_id, member_id) VALUES (@s, @m) ON CONFLICT DO NOTHING",
        ("s", sessionId), ("m", memberId)) > 0;

    public bool RemoveFromWaitlist(int sessionId, int memberId) => Execute(
        "DELETE FROM studio.session_waitlist WHERE session_id = @s AND member_id = @m", ("s", sessionId), ("m", memberId)) > 0;

    // ---------------- Bildirimler ----------------
    private const string NotificationColumns = "id, member_id, title, body, kind, created_at, read_at, email_status";

    public Notification? AddNotification(int memberId, string title, string body, string kind, string? dedupeKey) => Query($"""
        INSERT INTO studio.notifications (member_id, title, body, kind, dedupe_key) VALUES (@m, @title, @body, @kind, @key)
        ON CONFLICT (dedupe_key) WHERE dedupe_key IS NOT NULL DO NOTHING
        RETURNING {NotificationColumns}
        """, ReadNotification, ("m", memberId), ("title", title), ("body", body), ("kind", kind), ("key", Db(dedupeKey))).SingleOrDefault();

    public void SetEmailStatus(int notificationId, string status) => Execute(
        "UPDATE studio.notifications SET email_status = @status WHERE id = @id", ("status", status), ("id", notificationId));

    public IReadOnlyList<Notification> GetNotifications(int? memberId, int limit)
    {
        var sql = $"SELECT {NotificationColumns} FROM studio.notifications";
        var parameters = new List<(string, object)> { ("limit", limit) };
        if (memberId.HasValue) { sql += " WHERE member_id = @m"; parameters.Add(("m", memberId.Value)); }
        return Query(sql + " ORDER BY created_at DESC, id DESC LIMIT @limit", ReadNotification, parameters.ToArray());
    }

    public int CountUnread(int memberId) => (int)Scalar<long>(
        "SELECT count(*) FROM studio.notifications WHERE member_id = @m AND read_at IS NULL", ("m", memberId));

    public bool MarkRead(int memberId, int? notificationId) => notificationId is null
        ? Execute("UPDATE studio.notifications SET read_at = now() WHERE member_id = @m AND read_at IS NULL", ("m", memberId)) >= 0
        : Execute("UPDATE studio.notifications SET read_at = coalesce(read_at, now()) WHERE member_id = @m AND id = @id",
            ("m", memberId), ("id", notificationId.Value)) > 0;

    public DateTimeOffset? LastNotificationAt(int memberId, string kind) => Query(
        "SELECT max(created_at) FROM studio.notifications WHERE member_id = @m AND kind = @kind",
        row => row.IsDBNull(0) ? (DateTimeOffset?)null : row.GetFieldValue<DateTimeOffset>(0), ("m", memberId), ("kind", kind)).Single();

    // ---------------- Pilates Hafıza Haritası ----------------
    private const string GoalColumns = "id, member_id, title, target_lessons, created_at, completed_at";

    public IReadOnlyList<MemberGoal> GetGoals(int memberId) => Query(
        $"SELECT {GoalColumns} FROM studio.member_goals WHERE member_id = @m ORDER BY created_at, id", ReadGoal, ("m", memberId));
    public MemberGoal? GetGoal(int id) => Query($"SELECT {GoalColumns} FROM studio.member_goals WHERE id = @id", ReadGoal, ("id", id)).SingleOrDefault();
    public MemberGoal AddGoal(int memberId, string title, int? targetLessons) => Query($"""
        INSERT INTO studio.member_goals (member_id, title, target_lessons) VALUES (@m, @title, @target) RETURNING {GoalColumns}
        """, ReadGoal, ("m", memberId), ("title", title), ("target", Db(targetLessons))).Single();
    public void SetGoalCompleted(int id, DateTimeOffset? completedAt) => Execute(
        "UPDATE studio.member_goals SET completed_at = @at WHERE id = @id", ("at", Db(completedAt?.ToUniversalTime())), ("id", id));
    public bool DeleteGoal(int id) => Execute("DELETE FROM studio.member_goals WHERE id = @id", ("id", id)) > 0;

    public IReadOnlyList<TrainerNote> GetNotes(int memberId) => Query(
        "SELECT id, member_id, trainer_id, note, created_at FROM studio.trainer_notes WHERE member_id = @m ORDER BY created_at DESC, id DESC",
        ReadNote, ("m", memberId));
    public TrainerNote AddNote(int memberId, int? trainerId, string note) => Query("""
        INSERT INTO studio.trainer_notes (member_id, trainer_id, note) VALUES (@m, @t, @note)
        RETURNING id, member_id, trainer_id, note, created_at
        """, ReadNote, ("m", memberId), ("t", Db(trainerId)), ("note", note)).Single();
    public bool DeleteNote(int id) => Execute("DELETE FROM studio.trainer_notes WHERE id = @id", ("id", id)) > 0;

    // ---------------- Ayarlar ve gelir ----------------
    public IReadOnlyDictionary<string, string> GetSettings() => Query("SELECT key, value FROM studio.settings",
        row => (Key: row.GetString(0), Value: row.GetString(1))).ToDictionary(x => x.Key, x => x.Value);

    public void SaveSettings(IReadOnlyDictionary<string, string> values) => InTransaction((connection, transaction) =>
    {
        foreach (var (key, value) in values)
            Exec(connection, transaction, """
                INSERT INTO studio.settings (key, value) VALUES (@k, @v) ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value
                """, ("k", key), ("v", value));
    });

    public decimal GetCollected(DateTimeOffset fromUtc, DateTimeOffset toUtc) => Scalar<decimal>("""
        SELECT COALESCE(SUM(amount), 0) FROM studio.membership_dues WHERE is_paid AND paid_at >= @from AND paid_at < @to
        """, ("from", fromUtc.ToUniversalTime()), ("to", toUtc.ToUniversalTime()));

    // ---------------- Yardımcılar ----------------
    private static object Db<T>(T? value) => value is null ? DBNull.Value : (object)value;
    private static bool? NullableBool(NpgsqlDataReader row, int i) => row.IsDBNull(i) ? null : row.GetBoolean(i);
    private static MemberProfile DefaultProfile(int memberId) => new(memberId, null, null, true, null, null, null, null, null);

    private List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = Create(sql, parameters);
        using var reader = command.ExecuteReader();
        var results = new List<T>();
        while (reader.Read()) results.Add(map(reader));
        return results;
    }
    private T Scalar<T>(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Create(sql, parameters);
        return (T)command.ExecuteScalar()!;
    }
    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Create(sql, parameters);
        return command.ExecuteNonQuery();
    }
    private NpgsqlCommand Create(string sql, (string Name, object Value)[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command;
    }
    private void InTransaction(Action<NpgsqlConnection, NpgsqlTransaction> work)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        work(connection, transaction);
        transaction.Commit();
    }
    private static NpgsqlCommand Command(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command;
    }
    private static int Exec(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteNonQuery();
    }
    private static bool Exists(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteScalar() is not null;
    }

    private static AdminUser ReadAdmin(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetString(2),
        row.IsDBNull(3) ? null : row.GetString(3), row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5),
        row.IsDBNull(6) ? null : row.GetFieldValue<DateTimeOffset>(6), row.GetInt32(7));
    private static MemberProfile ReadProfile(NpgsqlDataReader row) => new(row.GetInt32(0),
        row.IsDBNull(1) ? null : row.GetString(1), row.IsDBNull(2) ? null : row.GetString(2), row.GetBoolean(3),
        row.IsDBNull(4) ? null : row.GetFieldValue<DateOnly>(4), row.IsDBNull(5) ? null : row.GetFieldValue<DateOnly>(5),
        row.IsDBNull(6) ? null : row.GetInt32(6), row.IsDBNull(7) ? null : row.GetString(7), row.GetFieldValue<DateTimeOffset>(8));
    private static WaitlistEntry ReadWaitlist(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetFieldValue<DateTimeOffset>(2));
    private static Notification ReadNotification(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetString(2),
        row.GetString(3), row.GetString(4), row.GetFieldValue<DateTimeOffset>(5),
        row.IsDBNull(6) ? null : row.GetFieldValue<DateTimeOffset>(6), row.IsDBNull(7) ? null : row.GetString(7));
    private static MemberGoal ReadGoal(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetString(2),
        row.IsDBNull(3) ? null : row.GetInt32(3), row.GetFieldValue<DateTimeOffset>(4), row.IsDBNull(5) ? null : row.GetFieldValue<DateTimeOffset>(5));
    private static TrainerNote ReadNote(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1),
        row.IsDBNull(2) ? null : row.GetInt32(2), row.GetString(3), row.GetFieldValue<DateTimeOffset>(4));
}
