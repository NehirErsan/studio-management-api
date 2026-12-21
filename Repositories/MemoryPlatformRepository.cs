using StudioManagement.Models;
using StudioManagement.Services;

namespace StudioManagement.Repositories;

// (EKLENDİ) Platform verilerini uygulama belleğinde tutar (Storage:Provider = Memory).
// Oturum ve rezervasyon kayıtları MockStudioRepository'den okunur; burada yalnızca ek bilgiler saklanır.
// Uygulama yeniden başlayınca sıfırlanır; ilk yönetici hesabı her açılışta kurulum ekranından oluşturulur.
public class MemoryPlatformRepository : IPlatformRepository
{
    private readonly object gate = new();
    private readonly IStudioRepository studio;
    private readonly StudioClock clock;
    private readonly List<AdminUser> admins = [];
    private readonly Dictionary<int, MemberProfile> profiles = [];
    private readonly Dictionary<(int Session, int Member), bool?> attendance = [];
    private readonly List<(int Session, int Member, bool ByMember, DateTimeOffset At)> cancellations = [];
    private readonly List<WaitlistEntry> waitlist = [];
    private readonly List<(Notification Item, string? Key)> notifications = [];
    private readonly List<MemberGoal> goals = [];
    private readonly List<TrainerNote> notes = [];
    private readonly Dictionary<string, string> settings = new()
    {
        ["studioName"] = "Denge Studio", ["phone"] = "", ["email"] = "", ["address"] = "",
        ["dueDay"] = "10", ["reminderDays"] = "7", ["inactiveDays"] = "14", ["cancelThreshold"] = "3", ["cancelWindowHours"] = "2"
    };
    private int nextAdminId = 1, nextNotificationId = 1, nextGoalId = 1, nextNoteId = 1;

    public MemoryPlatformRepository(IStudioRepository studio, StudioClock clock)
    {
        this.studio = studio;
        this.clock = clock;
        var today = clock.Today;
        // Örnek üyelere üyelik bilgisi (database/04_platform.sql ile aynı kural).
        foreach (var member in studio.GetMembers())
            profiles[member.Id] = new MemberProfile(member.Id, null, null, true, today.AddDays(-member.Id * 9),
                today.AddDays(member.Id * 4), member.Id % 3 == 0 ? null : 8 + member.Id, null, clock.UtcNow);
    }

    // ---------------- Yönetici hesapları ----------------
    public int CountAdmins() { lock (gate) return admins.Count; }
    public AdminUser? FindAdmin(string usernameOrEmail)
    {
        var key = usernameOrEmail.Trim();
        lock (gate) return admins.Find(a => string.Equals(a.Username, key, StringComparison.OrdinalIgnoreCase)
                                           || string.Equals(a.Email, key, StringComparison.OrdinalIgnoreCase));
    }
    public AdminUser? GetAdmin(int id) { lock (gate) return admins.Find(a => a.Id == id); }
    public AdminUser AddAdmin(string username, string fullName, string? email, string passwordHash)
    {
        lock (gate)
        {
            if (admins.Any(a => a.Username == username || (email is not null && string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase))))
                throw new ConflictException("Bu kullanıcı adı veya e-posta zaten kayıtlı.");
            var admin = new AdminUser(nextAdminId++, username, fullName, email, passwordHash);
            admins.Add(admin);
            return admin;
        }
    }
    public void UpdateAdminPassword(int id, string passwordHash) => ReplaceAdmin(id, a => a with
    {
        PasswordHash = passwordHash, ResetCodeHash = null, ResetExpiresAt = null, ResetAttempts = 0
    });
    public void SetAdminResetCode(int id, string? codeHash, DateTimeOffset? expiresAt, int attempts) =>
        ReplaceAdmin(id, a => a with { ResetCodeHash = codeHash, ResetExpiresAt = expiresAt, ResetAttempts = attempts });
    private void ReplaceAdmin(int id, Func<AdminUser, AdminUser> change)
    {
        lock (gate) { var i = admins.FindIndex(a => a.Id == id); if (i >= 0) admins[i] = change(admins[i]); }
    }

    // ---------------- Üyelik profili ----------------
    public MemberProfile GetProfile(int memberId)
    {
        lock (gate) return profiles.TryGetValue(memberId, out var p) ? p : new MemberProfile(memberId, null, null, true, null, null, null, null, null);
    }
    public IReadOnlyList<MemberProfile> GetProfiles() { lock (gate) return profiles.Values.OrderBy(p => p.MemberId).ToArray(); }
    public void SaveProfile(MemberProfile profile)
    {
        lock (gate)
        {
            var existing = profiles.GetValueOrDefault(profile.MemberId);
            profiles[profile.MemberId] = profile with { PasswordHash = existing?.PasswordHash, CreatedAt = existing?.CreatedAt ?? clock.UtcNow };
        }
    }
    public void SetMemberPassword(int memberId, string passwordHash)
    {
        lock (gate) profiles[memberId] = (profiles.GetValueOrDefault(memberId)
            ?? new MemberProfile(memberId, null, null, true, null, null, null, null, clock.UtcNow)) with { PasswordHash = passwordHash };
    }
    public void DeleteMemberData(int memberId)
    {
        lock (gate)
        {
            profiles.Remove(memberId);
            foreach (var key in attendance.Keys.Where(k => k.Member == memberId).ToArray()) attendance.Remove(key);
            cancellations.RemoveAll(c => c.Member == memberId);
            waitlist.RemoveAll(w => w.MemberId == memberId);
            notifications.RemoveAll(n => n.Item.MemberId == memberId);
            goals.RemoveAll(g => g.MemberId == memberId);
            notes.RemoveAll(n => n.MemberId == memberId);
        }
    }

    // ---------------- Rezervasyon ----------------
    public ReserveResult TryReserve(int sessionId, int memberId)
    {
        lock (gate)
        {
            var session = studio.GetSession(sessionId);
            if (session is null) return ReserveResult.SessionNotFound;
            if (studio.GetSessionBookings(sessionId).Any(b => b.MemberId == memberId)) return ReserveResult.AlreadyBooked;
            var conflict = studio.GetSessions(session.Date).Any(other =>
                Math.Abs((other.Time.ToTimeSpan() - session.Time.ToTimeSpan()).TotalMinutes) < 60
                && studio.GetSessionBookings(other.Id).Any(b => b.MemberId == memberId));
            if (conflict) return ReserveResult.TimeConflict;
            if (studio.GetSessionBookings(sessionId).Count >= session.Capacity) return ReserveResult.Full;
            var profile = profiles.GetValueOrDefault(memberId);
            if (profile?.LessonCredits is <= 0) return ReserveResult.NoCredit;
            if (!studio.TryAddSessionBooking(sessionId, memberId, session.Capacity)) return ReserveResult.Full;
            if (profile?.LessonCredits is int left) profiles[memberId] = profile with { LessonCredits = left - 1 };
            waitlist.RemoveAll(w => w.SessionId == sessionId && w.MemberId == memberId);
            return ReserveResult.Booked;
        }
    }

    public bool ReleaseReservation(int sessionId, int memberId, bool byMember, bool refund)
    {
        lock (gate)
        {
            if (!studio.RemoveSessionBooking(sessionId, memberId)) return false;
            attendance.Remove((sessionId, memberId));
            cancellations.Add((sessionId, memberId, byMember, clock.UtcNow));
            if (refund) RefundCredit(memberId);
            return true;
        }
    }

    public IReadOnlyList<BookingRecord> GetMemberBookings(int memberId)
    {
        lock (gate)
            return studio.GetSessions()
                .SelectMany(s => studio.GetSessionBookings(s.Id).Where(b => b.MemberId == memberId)
                    .Select(b => new BookingRecord(s.Id, memberId, s.Date, s.Time, s.LessonTypeId, s.RoomId, s.TrainerId, b.BookedAt,
                        attendance.GetValueOrDefault((s.Id, memberId)))))
                .OrderBy(b => b.Date).ThenBy(b => b.Time).ToArray();
    }

    public IReadOnlyDictionary<int, bool?> GetAttendance(int sessionId)
    {
        lock (gate) return studio.GetSessionBookings(sessionId).ToDictionary(b => b.MemberId, b => attendance.GetValueOrDefault((sessionId, b.MemberId)));
    }

    public bool SetAttendance(int sessionId, int memberId, bool? attended)
    {
        lock (gate)
        {
            if (!studio.GetSessionBookings(sessionId).Any(b => b.MemberId == memberId)) return false;
            attendance[(sessionId, memberId)] = attended;
            return true;
        }
    }

    public IReadOnlyList<MemberActivity> GetMemberActivity(DateTime nowLocal, DateTimeOffset cancellationsSince)
    {
        lock (gate)
        {
            var sessions = studio.GetSessions().Where(s => s.Date.ToDateTime(s.Time) <= nowLocal).ToArray();
            var attended = sessions.SelectMany(s => studio.GetSessionBookings(s.Id)
                    .Where(b => attendance.GetValueOrDefault((s.Id, b.MemberId)) != false)
                    .Select(b => (b.MemberId, s.Date)))
                .ToArray();
            return studio.GetMembers().Select(m =>
            {
                var mine = attended.Where(a => a.MemberId == m.Id).Select(a => a.Date).ToArray();
                return new MemberActivity(m.Id, mine.Length == 0 ? null : mine.Max(), mine.Length,
                    cancellations.Count(c => c.Member == m.Id && c.ByMember && c.At >= cancellationsSince));
            }).ToArray();
        }
    }

    public void RefundCredit(int memberId)
    {
        lock (gate)
            if (profiles.GetValueOrDefault(memberId) is { LessonCredits: int left } profile)
                profiles[memberId] = profile with { LessonCredits = Math.Min(left + 1, 1000) };
    }

    // ---------------- Bekleme listesi ----------------
    public IReadOnlyList<WaitlistEntry> GetWaitlist(int sessionId)
    {
        lock (gate) return waitlist.Where(w => w.SessionId == sessionId && studio.GetSession(sessionId) is not null)
            .OrderBy(w => w.JoinedAt).ToArray();
    }
    public IReadOnlyList<WaitlistEntry> GetMemberWaitlist(int memberId)
    {
        lock (gate) return waitlist.Where(w => w.MemberId == memberId && studio.GetSession(w.SessionId) is not null)
            .OrderBy(w => w.JoinedAt).ToArray();
    }
    public IReadOnlyList<WaitlistEntry> GetUpcomingWaitlist(DateOnly from)
    {
        lock (gate) return waitlist.Select(w => (Entry: w, Session: studio.GetSession(w.SessionId)))
            .Where(x => x.Session is not null && x.Session.Date >= from)
            .OrderBy(x => x.Session!.Date).ThenBy(x => x.Session!.Time).ThenBy(x => x.Entry.JoinedAt)
            .Select(x => x.Entry).ToArray();
    }
    public bool AddToWaitlist(int sessionId, int memberId)
    {
        lock (gate)
        {
            if (waitlist.Any(w => w.SessionId == sessionId && w.MemberId == memberId)) return false;
            waitlist.Add(new WaitlistEntry(sessionId, memberId, clock.UtcNow));
            return true;
        }
    }
    public bool RemoveFromWaitlist(int sessionId, int memberId)
    {
        lock (gate) return waitlist.RemoveAll(w => w.SessionId == sessionId && w.MemberId == memberId) > 0;
    }

    // ---------------- Bildirimler ----------------
    public Notification? AddNotification(int memberId, string title, string body, string kind, string? dedupeKey)
    {
        lock (gate)
        {
            if (dedupeKey is not null && notifications.Any(n => n.Key == dedupeKey)) return null;
            var item = new Notification(nextNotificationId++, memberId, title, body, kind, clock.UtcNow, null, null);
            notifications.Add((item, dedupeKey));
            return item;
        }
    }
    public void SetEmailStatus(int notificationId, string status)
    {
        lock (gate)
        {
            var i = notifications.FindIndex(n => n.Item.Id == notificationId);
            if (i >= 0) notifications[i] = (notifications[i].Item with { EmailStatus = status }, notifications[i].Key);
        }
    }
    public IReadOnlyList<Notification> GetNotifications(int? memberId, int limit)
    {
        lock (gate) return notifications.Select(n => n.Item).Where(n => memberId is null || n.MemberId == memberId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(limit).ToArray();
    }
    public int CountUnread(int memberId) { lock (gate) return notifications.Count(n => n.Item.MemberId == memberId && n.Item.ReadAt is null); }
    public bool MarkRead(int memberId, int? notificationId)
    {
        lock (gate)
        {
            var found = false;
            for (var i = 0; i < notifications.Count; i++)
            {
                var n = notifications[i].Item;
                if (n.MemberId != memberId || (notificationId is not null && n.Id != notificationId)) continue;
                found = true;
                if (n.ReadAt is null) notifications[i] = (n with { ReadAt = clock.UtcNow }, notifications[i].Key);
            }
            return found || notificationId is null;
        }
    }
    public DateTimeOffset? LastNotificationAt(int memberId, string kind)
    {
        lock (gate) return notifications.Where(n => n.Item.MemberId == memberId && n.Item.Kind == kind)
            .Select(n => (DateTimeOffset?)n.Item.CreatedAt).DefaultIfEmpty(null).Max();
    }

    // ---------------- Pilates Hafıza Haritası ----------------
    public IReadOnlyList<MemberGoal> GetGoals(int memberId) { lock (gate) return goals.Where(g => g.MemberId == memberId).OrderBy(g => g.CreatedAt).ToArray(); }
    public MemberGoal? GetGoal(int id) { lock (gate) return goals.Find(g => g.Id == id); }
    public MemberGoal AddGoal(int memberId, string title, int? targetLessons)
    {
        lock (gate) { var goal = new MemberGoal(nextGoalId++, memberId, title, targetLessons, clock.UtcNow, null); goals.Add(goal); return goal; }
    }
    public void SetGoalCompleted(int id, DateTimeOffset? completedAt)
    {
        lock (gate) { var i = goals.FindIndex(g => g.Id == id); if (i >= 0) goals[i] = goals[i] with { CompletedAt = completedAt }; }
    }
    public bool DeleteGoal(int id) { lock (gate) return goals.RemoveAll(g => g.Id == id) > 0; }
    public IReadOnlyList<TrainerNote> GetNotes(int memberId)
    {
        lock (gate) return notes.Where(n => n.MemberId == memberId).OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).ToArray();
    }
    public TrainerNote AddNote(int memberId, int? trainerId, string note)
    {
        lock (gate) { var item = new TrainerNote(nextNoteId++, memberId, trainerId, note, clock.UtcNow); notes.Add(item); return item; }
    }
    public bool DeleteNote(int id) { lock (gate) return notes.RemoveAll(n => n.Id == id) > 0; }

    // ---------------- Ayarlar ve gelir ----------------
    public IReadOnlyDictionary<string, string> GetSettings() { lock (gate) return new Dictionary<string, string>(settings); }
    public void SaveSettings(IReadOnlyDictionary<string, string> values)
    {
        lock (gate) foreach (var (key, value) in values) settings[key] = value;
    }
    public decimal GetCollected(DateTimeOffset fromUtc, DateTimeOffset toUtc) =>
        studio.GetDues(null, true, null).Where(d => d.PaidAt >= fromUtc && d.PaidAt < toUtc).Sum(d => d.Amount);
}
