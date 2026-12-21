namespace StudioManagement.Models;

// (EKLENDİ) Denge Studio platform kayıtları. Mevcut modeller (Member, Session, ...) değişmedi;
// yeni bilgiler ayrı kayıtlarda tutulur, böylece yönergedeki hazır uçlar aynı biçimde çalışmaya devam eder.

// Yönetici hesabı. PasswordHash düz şifre değil, PBKDF2 özetidir.
public record AdminUser(
    int Id,
    string Username,
    string FullName,
    string? Email,
    string PasswordHash,
    string? ResetCodeHash = null,
    DateTimeOffset? ResetExpiresAt = null,
    int ResetAttempts = 0);

// Üyelik profili. LessonCredits null ise sınırsız paket demektir.
public record MemberProfile(
    int MemberId,
    string? Email,
    string? Phone,
    bool IsActive,
    DateOnly? MembershipStart,
    DateOnly? MembershipEnd,
    int? LessonCredits,
    string? PasswordHash,
    DateTimeOffset? CreatedAt);

// Üyenin bir oturuma rezervasyonu, oturum bilgileriyle birlikte (ders geçmişi ve takvim için).
public record BookingRecord(
    int SessionId,
    int MemberId,
    DateOnly Date,
    TimeOnly Time,
    int LessonTypeId,
    int RoomId,
    int TrainerId,
    DateTimeOffset BookedAt,
    bool? Attended);

// Devamlılık Radarı için üye başına gerçek kayıtlardan hesaplanan özet.
public record MemberActivity(
    int MemberId,
    DateOnly? LastAttended,
    int AttendedCount,
    int CancellationsSince);

public record WaitlistEntry(int SessionId, int MemberId, DateTimeOffset JoinedAt);

public record Notification(
    int Id,
    int MemberId,
    string Title,
    string Body,
    string Kind,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt,
    string? EmailStatus);

public record MemberGoal(int Id, int MemberId, string Title, int? TargetLessons, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public record TrainerNote(int Id, int MemberId, int? TrainerId, string Note, DateTimeOffset CreatedAt);

// Rezervasyon denemesinin sonucu: kural ihlalleri veritabanı kilidi altında, tek transaction'da kontrol edilir.
public enum ReserveResult { Booked, AlreadyBooked, Full, NoCredit, TimeConflict, SessionNotFound }
