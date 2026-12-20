using System.Globalization;
using StudioManagement.Models;
using StudioManagement.Services;

namespace StudioManagement.Repositories;

// Veritabanı olmadan çalışabilmek için örnek kayıtları uygulama belleğinde tutar.
// PostgresStudioRepository ile aynı sözleşmeyi uygular; yeniden başlatınca veriler sıfırlanır.
public class MockStudioRepository : IStudioRepository
{
    private readonly object gate = new();
    private readonly List<Room> rooms = [new(1, "Salon 1"), new(2, "Salon 2"), new(3, "Salon 3")];
    private readonly List<Trainer> trainers = [new(1, "Ece", 600), new(2, "Deniz", 550), new(3, "Ada", 650), new(4, "Can", 500)];
    private readonly List<LessonType> lessonTypes = [new(1, "Reformer"), new(2, "Mat Pilates"), new(3, "Yoga")];
    private readonly List<Member> members = Enumerable.Range(1, 12)
        .Select(id => new Member(id, $"Örnek Üye {id:00}", 1800)).ToList();
    private readonly List<Enrollment> enrollments = Enumerable.Range(1, 12)
        .Select(id => new Enrollment(id, (id - 1) % 3 + 1)).ToList();
    private readonly List<Session> sessions;
    private readonly List<MembershipDue> dues;
    private readonly List<SessionBooking> bookings = [];
    private int nextSessionId = 5;
    private int nextMemberId = 13;
    private int nextRoomId = 4;
    private int nextTrainerId = 5;
    private int nextLessonTypeId = 4;
    private readonly StudioClock clock;
    private readonly bool dailyDemoDates;
    private readonly DateOnly seedDate;

    public MockStudioRepository(StudioClock clock, bool dailyDemoDates = false)
    {
        this.clock = clock;
        this.dailyDemoDates = dailyDemoDates;
        var today = clock.Today;
        seedDate = today;
        sessions = [
            new(1, today, new TimeOnly(17, 0), 1, 1, 1),
            new(2, today, new TimeOnly(18, 0), 2, 2, 2),
            new(3, today.AddDays(1), new TimeOnly(10, 0), 3, 3, 3),
            new(4, today.AddDays(-1), new TimeOnly(16, 0), 1, 1, 4)
        ];
        var period = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        dues = [new(1, period, 1800, true, clock.UtcNow), new(2, period, 1800, false)];
        bookings.AddRange([new(1, 1, clock.UtcNow), new(1, 4, clock.UtcNow), new(2, 2, clock.UtcNow)]);
    }

    // Kopya listeler ve değiştirilemez record'lar, verinin dışarıdan değiştirilmesini önler.

    // ---------------- Salon ----------------
    public IReadOnlyList<Room> GetRooms() { lock (gate) return rooms.ToArray(); }
    public Room? GetRoom(int id) { lock (gate) return rooms.Find(x => x.Id == id); }
    public Room AddRoom(string name) { lock (gate) { var room = new Room(nextRoomId++, name); rooms.Add(room); return room; } }
    public void UpdateRoom(Room room) { lock (gate) rooms[IndexOf(rooms, x => x.Id == room.Id)] = room; }
    public void DeleteRoom(int id) { lock (gate) rooms.RemoveAt(IndexOf(rooms, x => x.Id == id)); }
    public int MoveSessionsToRoom(int fromRoomId, int toRoomId)
    {
        lock (gate)
        {
            var moved = 0;
            for (var i = 0; i < sessions.Count; i++)
                if (sessions[i].RoomId == fromRoomId) { sessions[i] = sessions[i] with { RoomId = toRoomId }; moved++; }
            return moved;
        }
    }

    // ---------------- Eğitmen ----------------
    public IReadOnlyList<Trainer> GetTrainers() { lock (gate) return trainers.ToArray(); }
    public Trainer? GetTrainer(int id) { lock (gate) return trainers.Find(x => x.Id == id); }
    public Trainer AddTrainer(string name, decimal hourlyFee)
    {
        lock (gate) { var trainer = new Trainer(nextTrainerId++, name, hourlyFee); trainers.Add(trainer); return trainer; }
    }
    public void UpdateTrainer(Trainer trainer) { lock (gate) trainers[IndexOf(trainers, x => x.Id == trainer.Id)] = trainer; }
    public void DeleteTrainer(int id) { lock (gate) trainers.RemoveAt(IndexOf(trainers, x => x.Id == id)); }

    // ---------------- Ders türü ----------------
    public IReadOnlyList<LessonType> GetLessonTypes() { lock (gate) return lessonTypes.ToArray(); }
    public LessonType? GetLessonType(int id) { lock (gate) return lessonTypes.Find(x => x.Id == id); }
    public LessonType AddLessonType(string name)
    {
        lock (gate) { var lesson = new LessonType(nextLessonTypeId++, name); lessonTypes.Add(lesson); return lesson; }
    }
    public void UpdateLessonType(LessonType lessonType) { lock (gate) lessonTypes[IndexOf(lessonTypes, x => x.Id == lessonType.Id)] = lessonType; }
    public void DeleteLessonType(int id) { lock (gate) lessonTypes.RemoveAt(IndexOf(lessonTypes, x => x.Id == id)); }

    // ---------------- Bağlı kayıt sayıları ----------------
    public int CountSessionsByRoom(int roomId) { lock (gate) return sessions.Count(x => x.RoomId == roomId); }
    public int CountSessionsByTrainer(int trainerId) { lock (gate) return sessions.Count(x => x.TrainerId == trainerId); }
    public int CountSessionsByLessonType(int lessonTypeId) { lock (gate) return sessions.Count(x => x.LessonTypeId == lessonTypeId); }
    public int CountEnrollmentsByLessonType(int lessonTypeId) { lock (gate) return enrollments.Count(x => x.LessonTypeId == lessonTypeId); }

    // ---------------- Ders programı ----------------
    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? from = null, DateOnly? to = null)
    {
        lock (gate) return sessions.Select(Shift)
            .Where(x => (!date.HasValue || x.Date == date) && (!from.HasValue || x.Date >= from) &&
                        (!to.HasValue || x.Date < to) && (!roomId.HasValue || x.RoomId == roomId))
            .OrderBy(x => x.Date).ThenBy(x => x.Time).ThenBy(x => x.Id).ToArray();
    }
    public Session? GetSession(int id) { lock (gate) { var s = sessions.Find(x => x.Id == id); return s is null ? null : Shift(s); } }
    public Session AddSession(Session session)
    {
        lock (gate)
        {
            var saved = session with { Id = nextSessionId++ };
            sessions.Add(saved);
            return saved;
        }
    }
    public void UpdateSession(Session session) { lock (gate) sessions[IndexOf(sessions, x => x.Id == session.Id)] = session; }
    public void DeleteSession(int id)
    {
        lock (gate)
        {
            var index = IndexOf(sessions, x => x.Id == id);
            bookings.RemoveAll(x => x.SessionId == id);
            sessions.RemoveAt(index);
        }
    }
    // Public demo modunda örnek oturumların günü her okumada bugüne göre kaydırılır.
    private Session Shift(Session x) => dailyDemoDates && x.Id < 5
        ? x with { Date = clock.Today.AddDays(x.Date.DayNumber - seedDate.DayNumber) } : x;

    // ---------------- Üye–oturum kayıtları ----------------
    public IReadOnlyList<SessionBooking> GetSessionBookings(int sessionId)
    {
        lock (gate) return bookings.Where(x => x.SessionId == sessionId).OrderBy(x => x.BookedAt).ThenBy(x => x.MemberId).ToArray();
    }
    public IReadOnlyDictionary<int, int> GetBookingCounts(IReadOnlyCollection<int> sessionIds)
    {
        lock (gate) return bookings.Where(x => sessionIds.Contains(x.SessionId))
            .GroupBy(x => x.SessionId).ToDictionary(g => g.Key, g => g.Count());
    }
    public bool TryAddSessionBooking(int sessionId, int memberId, int capacity)
    {
        lock (gate)
        {
            if (bookings.Count(x => x.SessionId == sessionId) >= capacity) return false;
            bookings.Add(new SessionBooking(sessionId, memberId, clock.UtcNow));
            return true;
        }
    }
    public bool RemoveSessionBooking(int sessionId, int memberId)
    {
        lock (gate) return bookings.RemoveAll(x => x.SessionId == sessionId && x.MemberId == memberId) > 0;
    }

    // ---------------- Üye ve aylık aidat tutarı ----------------
    public IReadOnlyList<Member> GetMembers() { lock (gate) return members.ToArray(); }
    public Member? GetMember(int id) { lock (gate) return members.Find(x => x.Id == id); }
    public Member AddMember(string name)
    {
        lock (gate)
        {
            var member = new Member(nextMemberId++, name, 0);
            members.Add(member);
            return member;
        }
    }
    public void UpdateMemberName(int id, string name)
    {
        lock (gate) { var index = IndexOf(members, x => x.Id == id); members[index] = members[index] with { Name = name }; }
    }
    public void UpdateMonthlyFee(int id, decimal amount)
    {
        lock (gate) { var index = IndexOf(members, x => x.Id == id); members[index] = members[index] with { MonthlyFee = amount }; }
    }
    public void DeleteMember(int id)
    {
        lock (gate)
        {
            // Yalnızca bu kimliğe sahip üye ve ona bağlı kayıtlar kaldırılır.
            var index = IndexOf(members, x => x.Id == id);
            bookings.RemoveAll(x => x.MemberId == id);
            enrollments.RemoveAll(x => x.MemberId == id);
            dues.RemoveAll(x => x.MemberId == id);
            members.RemoveAt(index);
        }
    }

    // ---------------- Üye ders kayıtları ----------------
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId)
    {
        lock (gate) return enrollments.Where(x => x.MemberId == memberId).ToArray();
    }
    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds)
    {
        lock (gate)
        {
            enrollments.RemoveAll(x => x.MemberId == memberId);
            enrollments.AddRange(lessonTypeIds.Select(id => new Enrollment(memberId, id)));
        }
    }

    // ---------------- Aylık ödeme kayıtları ----------------
    public MembershipDue? GetDue(int memberId, string period)
    {
        lock (gate) return dues.Find(x => x.MemberId == memberId && x.Period == period);
    }
    public void SaveDue(MembershipDue due)
    {
        lock (gate)
        {
            dues.RemoveAll(x => x.MemberId == due.MemberId && x.Period == due.Period);
            dues.Add(due);
        }
    }
    public IReadOnlyList<MembershipDue> GetDues(string? period, bool? isPaid, int? memberId)
    {
        lock (gate) return dues.Where(x => (period is null || x.Period == period) && (!isPaid.HasValue || x.IsPaid == isPaid)
                && (!memberId.HasValue || x.MemberId == memberId))
            .OrderByDescending(x => x.Period, StringComparer.Ordinal).ThenBy(x => x.MemberId).ToArray();
    }
    public bool DeleteDue(int memberId, string period)
    {
        lock (gate) return dues.RemoveAll(x => x.MemberId == memberId && x.Period == period) > 0;
    }

    // ---------------- Raporlar ----------------
    public FinanceTotals GetFinanceTotals(DateTimeOffset weekFrom, DateTimeOffset weekTo,
        DateTimeOffset monthFrom, DateTimeOffset monthTo, string period)
    {
        lock (gate)
        {
            bool PaidIn(MembershipDue d, DateTimeOffset from, DateTimeOffset to) => d.IsPaid && d.PaidAt >= from && d.PaidAt < to;
            var week = dues.Where(d => PaidIn(d, weekFrom, weekTo)).ToArray();
            var month = dues.Where(d => PaidIn(d, monthFrom, monthTo)).ToArray();
            var monthPending = dues.Where(d => !d.IsPaid && d.Period == period).ToArray();
            var pending = dues.Where(d => !d.IsPaid).ToArray();
            return new FinanceTotals(week.Sum(d => d.Amount), week.Length, month.Sum(d => d.Amount), month.Length,
                monthPending.Sum(d => d.Amount), monthPending.Length, pending.Sum(d => d.Amount), pending.Length);
        }
    }
    public IReadOnlyDictionary<string, decimal> GetCollectedByMonth(DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        lock (gate) return dues.Where(d => d.IsPaid && d.PaidAt >= fromUtc && d.PaidAt < toUtc)
            .GroupBy(d => clock.ToLocal(d.PaidAt!.Value).ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => g.Sum(d => d.Amount));
    }
    public IReadOnlyDictionary<string, decimal> GetPendingByPeriod(string fromPeriod, string toPeriod)
    {
        lock (gate) return dues.Where(d => !d.IsPaid && string.CompareOrdinal(d.Period, fromPeriod) >= 0 && string.CompareOrdinal(d.Period, toPeriod) <= 0)
            .GroupBy(d => d.Period).ToDictionary(g => g.Key, g => g.Sum(d => d.Amount));
    }
    public IReadOnlyList<TrainerWorkload> GetTrainerWorkload(DateOnly from, DateOnly to)
    {
        lock (gate) return trainers.Select(t => new TrainerWorkload(t.Id, t.Name, t.HourlyFee,
            sessions.Select(Shift).Count(s => s.TrainerId == t.Id && s.Date >= from && s.Date < to))).ToArray();
    }

    private static int IndexOf<T>(List<T> list, Predicate<T> match)
    {
        var index = list.FindIndex(match);
        return index >= 0 ? index : throw new KeyNotFoundException("Kayıt bulunamadı.");
    }
}
