using StudioManagement.Models;

namespace StudioManagement.Repositories;

// (EKLENDİ) Giriş, üyelik, rezervasyon, bildirim, hafıza haritası ve ayar verileri.
// IStudioRepository'deki hazır sözleşme bozulmadan yeni özellikler bu arayüzden gelir.
// Postgres (Supabase) ve bellek (Memory) için iki uygulaması vardır; servisler hangisi olduğunu bilmez.
public interface IPlatformRepository
{
    // ---------------- Yönetici hesapları ----------------
    int CountAdmins();
    AdminUser? FindAdmin(string usernameOrEmail);
    AdminUser? GetAdmin(int id);
    AdminUser AddAdmin(string username, string fullName, string? email, string passwordHash);
    void UpdateAdminPassword(int id, string passwordHash);
    void SetAdminResetCode(int id, string? codeHash, DateTimeOffset? expiresAt, int attempts);

    // ---------------- Üyelik profili ----------------
    MemberProfile GetProfile(int memberId);                    // profil yoksa varsayılan değerler döner
    IReadOnlyList<MemberProfile> GetProfiles();
    void SaveProfile(MemberProfile profile);
    void SetMemberPassword(int memberId, string passwordHash);
    void DeleteMemberData(int memberId);                       // bellek modunda bağlı kayıtları temizler

    // ---------------- Rezervasyon ----------------
    // Kapasite, aynı saatte ikinci ders, ders hakkı ve mükerrer kayıt tek kilitli işlemde kontrol edilir.
    ReserveResult TryReserve(int sessionId, int memberId);
    // Rezervasyonu kaldırır, iptal geçmişine yazar; refund=true ise ders hakkı iade edilir.
    bool ReleaseReservation(int sessionId, int memberId, bool byMember, bool refund);
    IReadOnlyList<BookingRecord> GetMemberBookings(int memberId);
    IReadOnlyDictionary<int, bool?> GetAttendance(int sessionId);
    bool SetAttendance(int sessionId, int memberId, bool? attended);
    IReadOnlyList<MemberActivity> GetMemberActivity(DateTime nowLocal, DateTimeOffset cancellationsSince);
    void RefundCredit(int memberId);

    // ---------------- Bekleme listesi ----------------
    IReadOnlyList<WaitlistEntry> GetWaitlist(int sessionId);
    IReadOnlyList<WaitlistEntry> GetMemberWaitlist(int memberId);
    IReadOnlyList<WaitlistEntry> GetUpcomingWaitlist(DateOnly from);
    bool AddToWaitlist(int sessionId, int memberId);
    bool RemoveFromWaitlist(int sessionId, int memberId);

    // ---------------- Bildirimler ----------------
    // dedupeKey verilirse ve aynı anahtar daha önce kullanıldıysa null döner (ikinci hatırlatma gitmez).
    Notification? AddNotification(int memberId, string title, string body, string kind, string? dedupeKey);
    void SetEmailStatus(int notificationId, string status);
    IReadOnlyList<Notification> GetNotifications(int? memberId, int limit);
    int CountUnread(int memberId);
    bool MarkRead(int memberId, int? notificationId);
    DateTimeOffset? LastNotificationAt(int memberId, string kind);

    // ---------------- Pilates Hafıza Haritası ----------------
    IReadOnlyList<MemberGoal> GetGoals(int memberId);
    MemberGoal? GetGoal(int id);
    MemberGoal AddGoal(int memberId, string title, int? targetLessons);
    void SetGoalCompleted(int id, DateTimeOffset? completedAt);
    bool DeleteGoal(int id);
    IReadOnlyList<TrainerNote> GetNotes(int memberId);
    TrainerNote AddNote(int memberId, int? trainerId, string note);
    bool DeleteNote(int id);

    // ---------------- Ayarlar ve gelir ----------------
    IReadOnlyDictionary<string, string> GetSettings();
    void SaveSettings(IReadOnlyDictionary<string, string> values);
    decimal GetCollected(DateTimeOffset fromUtc, DateTimeOffset toUtc);
}
