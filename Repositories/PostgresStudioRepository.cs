using Npgsql;
using StudioManagement.Models;

namespace StudioManagement.Repositories;

// Kayıtları kalıcı saklamak için aynı veri işlemlerini PostgreSQL’de (Supabase) yürütür.
// Aynı sözleşme ve modeller: Controller / Service / DTO katmanları değişmez.
// Tüm sorgular parametrelidir (@id gibi); kullanıcı girdisi SQL metnine eklenmez.
public class PostgresStudioRepository(NpgsqlDataSource dataSource) : IStudioRepository
{
    public void CheckConnection()
    {
        using var command = dataSource.CreateCommand("""
            SELECT id, name FROM studio.rooms LIMIT 0;
            SELECT id, name, hourly_fee FROM studio.trainers LIMIT 0;
            SELECT id, name FROM studio.lesson_types LIMIT 0;
            SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id, capacity FROM studio.sessions LIMIT 0;
            SELECT id, name, monthly_fee FROM studio.members LIMIT 0;
            SELECT member_id, lesson_type_id FROM studio.enrollments LIMIT 0;
            SELECT member_id, period, amount, is_paid, paid_at, payment_method FROM studio.membership_dues LIMIT 0;
            SELECT session_id, member_id, booked_at, attended FROM studio.session_bookings LIMIT 0;
            SELECT id FROM studio.admin_users LIMIT 0;
            SELECT member_id FROM studio.member_profiles LIMIT 0;
            SELECT id FROM studio.booking_cancellations LIMIT 0;
            SELECT session_id FROM studio.session_waitlist LIMIT 0;
            SELECT id FROM studio.notifications LIMIT 0;
            SELECT id FROM studio.member_goals LIMIT 0;
            SELECT id FROM studio.trainer_notes LIMIT 0;
            SELECT key FROM studio.settings LIMIT 0;
            """);
        command.ExecuteNonQuery();
    }

    // ---------------- Salon ----------------
    public IReadOnlyList<Room> GetRooms() => Query("SELECT id, name FROM studio.rooms ORDER BY id", ReadRoom);
    public Room? GetRoom(int id) => Query("SELECT id, name FROM studio.rooms WHERE id = @id", ReadRoom, ("id", id)).SingleOrDefault();
    public Room AddRoom(string name) => Query("INSERT INTO studio.rooms (name) VALUES (@name) RETURNING id, name",
        ReadRoom, ("name", name)).Single();
    public void UpdateRoom(Room room) => Update("UPDATE studio.rooms SET name = @name WHERE id = @id",
        ("name", room.Name), ("id", room.Id));
    public void DeleteRoom(int id) => Update("DELETE FROM studio.rooms WHERE id = @id", ("id", id));
    public int MoveSessionsToRoom(int fromRoomId, int toRoomId) => Execute(
        "UPDATE studio.sessions SET room_id = @to WHERE room_id = @from", ("to", toRoomId), ("from", fromRoomId));

    // ---------------- Eğitmen ----------------
    public IReadOnlyList<Trainer> GetTrainers() => Query("SELECT id, name, hourly_fee FROM studio.trainers ORDER BY id", ReadTrainer);
    public Trainer? GetTrainer(int id) => Query("SELECT id, name, hourly_fee FROM studio.trainers WHERE id = @id",
        ReadTrainer, ("id", id)).SingleOrDefault();
    public Trainer AddTrainer(string name, decimal hourlyFee) => Query("""
        INSERT INTO studio.trainers (name, hourly_fee) VALUES (@name, @fee) RETURNING id, name, hourly_fee
        """, ReadTrainer, ("name", name), ("fee", hourlyFee)).Single();
    public void UpdateTrainer(Trainer trainer) => Update("UPDATE studio.trainers SET name = @name, hourly_fee = @fee WHERE id = @id",
        ("name", trainer.Name), ("fee", trainer.HourlyFee), ("id", trainer.Id));
    public void DeleteTrainer(int id) => Update("DELETE FROM studio.trainers WHERE id = @id", ("id", id));

    // ---------------- Ders türü ----------------
    public IReadOnlyList<LessonType> GetLessonTypes() => Query("SELECT id, name FROM studio.lesson_types ORDER BY id", ReadLessonType);
    public LessonType? GetLessonType(int id) => Query("SELECT id, name FROM studio.lesson_types WHERE id = @id",
        ReadLessonType, ("id", id)).SingleOrDefault();
    public LessonType AddLessonType(string name) => Query("INSERT INTO studio.lesson_types (name) VALUES (@name) RETURNING id, name",
        ReadLessonType, ("name", name)).Single();
    public void UpdateLessonType(LessonType lessonType) => Update("UPDATE studio.lesson_types SET name = @name WHERE id = @id",
        ("name", lessonType.Name), ("id", lessonType.Id));
    public void DeleteLessonType(int id) => Update("DELETE FROM studio.lesson_types WHERE id = @id", ("id", id));

    // ---------------- Bağlı kayıt sayıları ----------------
    public int CountSessionsByRoom(int roomId) => Count("SELECT count(*) FROM studio.sessions WHERE room_id = @id", roomId);
    public int CountSessionsByTrainer(int trainerId) => Count("SELECT count(*) FROM studio.sessions WHERE trainer_id = @id", trainerId);
    public int CountSessionsByLessonType(int lessonTypeId) => Count("SELECT count(*) FROM studio.sessions WHERE lesson_type_id = @id", lessonTypeId);
    public int CountEnrollmentsByLessonType(int lessonTypeId) => Count("SELECT count(*) FROM studio.enrollments WHERE lesson_type_id = @id", lessonTypeId);

    // ---------------- Ders programı ----------------
    private const string SessionColumns = "id, session_date, start_time, lesson_type_id, room_id, trainer_id, capacity";

    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? from = null, DateOnly? to = null)
    {
        var sql = $"SELECT {SessionColumns} FROM studio.sessions WHERE true";
        var parameters = new List<(string, object)>();
        if (date.HasValue) { sql += " AND session_date = @date"; parameters.Add(("date", date.Value)); }
        if (from.HasValue) { sql += " AND session_date >= @from"; parameters.Add(("from", from.Value)); }
        if (to.HasValue) { sql += " AND session_date < @to"; parameters.Add(("to", to.Value)); }
        if (roomId.HasValue) { sql += " AND room_id = @room"; parameters.Add(("room", roomId.Value)); }
        return Query(sql + " ORDER BY session_date, start_time, id", ReadSession, parameters.ToArray());
    }
    public Session? GetSession(int id) => Query($"SELECT {SessionColumns} FROM studio.sessions WHERE id = @id",
        ReadSession, ("id", id)).SingleOrDefault();
    public Session AddSession(Session session) => Query($"""
        INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id, capacity)
        VALUES (@date, @time, @lesson, @room, @trainer, @capacity)
        RETURNING {SessionColumns}
        """, ReadSession, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId), ("capacity", session.Capacity)).Single();
    public void UpdateSession(Session session) => Update("""
        UPDATE studio.sessions SET session_date = @date, start_time = @time,
        lesson_type_id = @lesson, room_id = @room, trainer_id = @trainer, capacity = @capacity WHERE id = @id
        """, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId), ("capacity", session.Capacity), ("id", session.Id));

    public void DeleteSession(int id) => InTransaction((connection, transaction) =>
    {
        // Oturum silinince ona ait üye kayıtları anlamsız kalır; ikisi birlikte silinir ya da hiçbiri silinmez.
        Exec(connection, transaction, "DELETE FROM studio.session_bookings WHERE session_id = @id", ("id", id));
        if (Exec(connection, transaction, "DELETE FROM studio.sessions WHERE id = @id", ("id", id)) == 0)
            throw new KeyNotFoundException("Oturum bulunamadı.");
    });

    // ---------------- Üye–oturum kayıtları ----------------
    public IReadOnlyList<SessionBooking> GetSessionBookings(int sessionId) => Query("""
        SELECT session_id, member_id, booked_at FROM studio.session_bookings
        WHERE session_id = @id ORDER BY booked_at, member_id
        """, row => new SessionBooking(row.GetInt32(0), row.GetInt32(1), row.GetFieldValue<DateTimeOffset>(2)), ("id", sessionId));

    public IReadOnlyDictionary<int, int> GetBookingCounts(IReadOnlyCollection<int> sessionIds)
    {
        if (sessionIds.Count == 0) return new Dictionary<int, int>();
        // Liste ekranında N ayrı sorgu yerine tek GROUP BY sorgusu kullanılır.
        return Query("""
            SELECT session_id, count(*) FROM studio.session_bookings
            WHERE session_id = ANY(@ids) GROUP BY session_id
            """, row => (Id: row.GetInt32(0), Count: (int)row.GetInt64(1)), ("ids", sessionIds.ToArray()))
            .ToDictionary(x => x.Id, x => x.Count);
    }

    public bool TryAddSessionBooking(int sessionId, int memberId, int capacity)
    {
        var added = false;
        InTransaction((connection, transaction) =>
        {
            // Oturum satırı kilitlenir: aynı anda gelen iki kayıt isteği kapasiteyi aşamaz.
            using var lockCommand = new NpgsqlCommand("SELECT id FROM studio.sessions WHERE id = @id FOR UPDATE", connection, transaction);
            lockCommand.Parameters.AddWithValue("id", sessionId);
            if (lockCommand.ExecuteScalar() is null) throw new KeyNotFoundException("Oturum bulunamadı.");
            using var countCommand = new NpgsqlCommand("SELECT count(*) FROM studio.session_bookings WHERE session_id = @id", connection, transaction);
            countCommand.Parameters.AddWithValue("id", sessionId);
            if ((long)countCommand.ExecuteScalar()! >= capacity) return;
            Exec(connection, transaction, "INSERT INTO studio.session_bookings (session_id, member_id) VALUES (@session, @member)",
                ("session", sessionId), ("member", memberId));
            added = true;
        });
        return added;
    }

    public bool RemoveSessionBooking(int sessionId, int memberId) => Execute(
        "DELETE FROM studio.session_bookings WHERE session_id = @session AND member_id = @member",
        ("session", sessionId), ("member", memberId)) > 0;

    // ---------------- Üye ve aylık aidat tutarı ----------------
    public IReadOnlyList<Member> GetMembers() => Query("SELECT id, name, monthly_fee FROM studio.members ORDER BY id", ReadMember);
    public Member? GetMember(int id) => Query("SELECT id, name, monthly_fee FROM studio.members WHERE id = @id",
        ReadMember, ("id", id)).SingleOrDefault();
    public Member AddMember(string name) => Query("""
        INSERT INTO studio.members (name, monthly_fee) VALUES (@name, 0)
        RETURNING id, name, monthly_fee
        """, ReadMember, ("name", name)).Single();
    public void UpdateMemberName(int id, string name) => Update("UPDATE studio.members SET name = @name WHERE id = @id",
        ("name", name), ("id", id));
    public void UpdateMonthlyFee(int id, decimal amount) => Update("UPDATE studio.members SET monthly_fee = @amount WHERE id = @id",
        ("amount", amount), ("id", id));

    public void DeleteMember(int id) => InTransaction((connection, transaction) =>
    {
        // Silme ada göre değil, birincil anahtar (id) ile yapılır: aynı adlı diğer üye etkilenmez.
        // Bağlı kayıtlar önce silinir; adımlardan biri hata verirse transaction tamamen geri alınır.
        Exec(connection, transaction, "DELETE FROM studio.session_bookings WHERE member_id = @id", ("id", id));
        Exec(connection, transaction, "DELETE FROM studio.enrollments WHERE member_id = @id", ("id", id));
        Exec(connection, transaction, "DELETE FROM studio.membership_dues WHERE member_id = @id", ("id", id));
        if (Exec(connection, transaction, "DELETE FROM studio.members WHERE id = @id", ("id", id)) == 0)
            throw new KeyNotFoundException("Üye bulunamadı.");
    });

    // ---------------- Üye ders kayıtları ----------------
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId) => Query("""
        SELECT member_id, lesson_type_id FROM studio.enrollments WHERE member_id = @id ORDER BY lesson_type_id
        """, row => new Enrollment(row.GetInt32(0), row.GetInt32(1)), ("id", memberId));

    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds) => InTransaction((connection, transaction) =>
    {
        // Aynı üyenin iki eşzamanlı değişikliği birbirinin derslerini karıştırmaz.
        using var memberLock = new NpgsqlCommand("SELECT id FROM studio.members WHERE id = @id FOR UPDATE", connection, transaction);
        memberLock.Parameters.AddWithValue("id", memberId);
        if (memberLock.ExecuteScalar() is null) throw new KeyNotFoundException("Üye bulunamadı.");
        Exec(connection, transaction, "DELETE FROM studio.enrollments WHERE member_id = @id", ("id", memberId));
        foreach (var lessonId in lessonTypeIds)
            Exec(connection, transaction, "INSERT INTO studio.enrollments (member_id, lesson_type_id) VALUES (@member, @lesson)",
                ("member", memberId), ("lesson", lessonId));
    });

    // ---------------- Aylık ödeme kayıtları ----------------
    private const string DueColumns = "member_id, period, amount, is_paid, paid_at, payment_method";

    public MembershipDue? GetDue(int memberId, string period) => Query($"""
        SELECT {DueColumns} FROM studio.membership_dues WHERE member_id = @id AND period = @period
        """, ReadDue, ("id", memberId), ("period", period)).SingleOrDefault();

    public void SaveDue(MembershipDue due) => Execute("""
        INSERT INTO studio.membership_dues (member_id, period, amount, is_paid, paid_at, payment_method)
        VALUES (@id, @period, @amount, @paid, @paidAt, @method)
        ON CONFLICT (member_id, period) DO UPDATE
        SET amount = EXCLUDED.amount, is_paid = EXCLUDED.is_paid, paid_at = EXCLUDED.paid_at, payment_method = EXCLUDED.payment_method
        """, ("id", due.MemberId), ("period", due.Period), ("amount", due.Amount), ("paid", due.IsPaid),
        ("paidAt", (object?)due.PaidAt?.ToUniversalTime() ?? DBNull.Value), ("method", (object?)due.PaymentMethod ?? DBNull.Value));

    public IReadOnlyList<MembershipDue> GetDues(string? period, bool? isPaid, int? memberId)
    {
        var sql = $"SELECT {DueColumns} FROM studio.membership_dues WHERE true";
        var parameters = new List<(string, object)>();
        if (period is not null) { sql += " AND period = @period"; parameters.Add(("period", period)); }
        if (isPaid.HasValue) { sql += " AND is_paid = @paid"; parameters.Add(("paid", isPaid.Value)); }
        if (memberId.HasValue) { sql += " AND member_id = @member"; parameters.Add(("member", memberId.Value)); }
        return Query(sql + " ORDER BY period DESC, member_id", ReadDue, parameters.ToArray());
    }

    public bool DeleteDue(int memberId, string period) => Execute(
        "DELETE FROM studio.membership_dues WHERE member_id = @id AND period = @period",
        ("id", memberId), ("period", period)) > 0;

    // ---------------- Raporlar ----------------
    public FinanceTotals GetFinanceTotals(DateTimeOffset weekFrom, DateTimeOffset weekTo,
        DateTimeOffset monthFrom, DateTimeOffset monthTo, string period) => Query("""
        -- Tek sorgu, tabloyu bir kez tarar; FILTER ile dört ayrı toplam aynı anda hesaplanır.
        SELECT
            COALESCE(SUM(amount) FILTER (WHERE is_paid AND paid_at >= @weekFrom AND paid_at < @weekTo), 0),
            COUNT(*)             FILTER (WHERE is_paid AND paid_at >= @weekFrom AND paid_at < @weekTo),
            COALESCE(SUM(amount) FILTER (WHERE is_paid AND paid_at >= @monthFrom AND paid_at < @monthTo), 0),
            COUNT(*)             FILTER (WHERE is_paid AND paid_at >= @monthFrom AND paid_at < @monthTo),
            COALESCE(SUM(amount) FILTER (WHERE NOT is_paid AND period = @period), 0),
            COUNT(*)             FILTER (WHERE NOT is_paid AND period = @period),
            COALESCE(SUM(amount) FILTER (WHERE NOT is_paid), 0),
            COUNT(*)             FILTER (WHERE NOT is_paid)
        FROM studio.membership_dues
        """, row => new FinanceTotals(
            row.GetDecimal(0), (int)row.GetInt64(1),
            row.GetDecimal(2), (int)row.GetInt64(3),
            row.GetDecimal(4), (int)row.GetInt64(5),
            row.GetDecimal(6), (int)row.GetInt64(7)),
        ("weekFrom", weekFrom.ToUniversalTime()), ("weekTo", weekTo.ToUniversalTime()),
        ("monthFrom", monthFrom.ToUniversalTime()), ("monthTo", monthTo.ToUniversalTime()), ("period", period)).Single();

    public IReadOnlyDictionary<string, decimal> GetCollectedByMonth(DateTimeOffset fromUtc, DateTimeOffset toUtc) => Query("""
        SELECT to_char(paid_at AT TIME ZONE 'Europe/Istanbul', 'YYYY-MM') AS month, SUM(amount)
        FROM studio.membership_dues
        WHERE is_paid AND paid_at >= @from AND paid_at < @to
        GROUP BY 1
        """, row => (Month: row.GetString(0), Total: row.GetDecimal(1)),
        ("from", fromUtc.ToUniversalTime()), ("to", toUtc.ToUniversalTime()))
        .ToDictionary(x => x.Month, x => x.Total);

    public IReadOnlyDictionary<string, decimal> GetPendingByPeriod(string fromPeriod, string toPeriod) => Query("""
        SELECT period, SUM(amount) FROM studio.membership_dues
        WHERE NOT is_paid AND period >= @from AND period <= @to
        GROUP BY period
        """, row => (Period: row.GetString(0), Total: row.GetDecimal(1)), ("from", fromPeriod), ("to", toPeriod))
        .ToDictionary(x => x.Period, x => x.Total);

    public IReadOnlyList<TrainerWorkload> GetTrainerWorkload(DateOnly from, DateOnly to) => Query("""
        SELECT t.id, t.name, t.hourly_fee, COUNT(s.id)
        FROM studio.trainers t
        LEFT JOIN studio.sessions s ON s.trainer_id = t.id AND s.session_date >= @from AND s.session_date < @to
        GROUP BY t.id, t.name, t.hourly_fee
        ORDER BY t.id
        """, row => new TrainerWorkload(row.GetInt32(0), row.GetString(1), row.GetDecimal(2), (int)row.GetInt64(3)),
        ("from", from), ("to", to));

    // ---------------- Yardımcılar ----------------
    private List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        using var reader = command.ExecuteReader();
        var results = new List<T>();
        while (reader.Read()) results.Add(map(reader));
        return results;
    }
    // Etkilenen satır yoksa "kayıt bulunamadı" sayılır (404).
    private void Update(string sql, params (string Name, object Value)[] parameters)
    {
        if (Execute(sql, parameters) == 0) throw new KeyNotFoundException("Kayıt bulunamadı.");
    }
    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        return command.ExecuteNonQuery();
    }
    private int Count(string sql, int id)
    {
        using var command = CreateCommand(sql, new (string, object)[] { ("id", id) });
        return Convert.ToInt32(command.ExecuteScalar());
    }
    private void InTransaction(Action<NpgsqlConnection, NpgsqlTransaction> work)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        work(connection, transaction);
        transaction.Commit();
    }
    private static int Exec(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return command.ExecuteNonQuery();
    }
    private NpgsqlCommand CreateCommand(string sql, (string Name, object Value)[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return command;
    }
    private static Room ReadRoom(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1));
    private static LessonType ReadLessonType(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1));
    private static Trainer ReadTrainer(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2));
    private static Member ReadMember(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2));
    private static Session ReadSession(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetFieldValue<DateOnly>(1),
        row.GetFieldValue<TimeOnly>(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6));
    private static MembershipDue ReadDue(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2),
        row.GetBoolean(3), row.IsDBNull(4) ? null : row.GetFieldValue<DateTimeOffset>(4), row.IsDBNull(5) ? null : row.GetString(5));
}
