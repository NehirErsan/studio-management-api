using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// (EKLENDİ) Denge Studio platform uçlarının JSON sözleşmeleri.
// DataAnnotations ilk savunma hattıdır; servisler aynı kuralları tekrar uygular.

// ---------------- Giriş ve oturum ----------------
public record AuthUserDto(string Role, int Id, string Name);
public record SetupStatusDto(bool NeedsSetup, string StudioName);
public record MessageDto(string Message);

public class AdminSetupRequest
{
    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")] public string Username { get; set; } = "";
    [Required(ErrorMessage = "Ad soyad zorunludur.")] public string FullName { get; set; } = "";
    [Required(ErrorMessage = "Şifre zorunludur.")] public string Password { get; set; } = "";
}

public class AdminLoginRequest
{
    [Required(ErrorMessage = "Kullanıcı adı veya e-posta zorunludur.")] public string Username { get; set; } = "";
    [Required(ErrorMessage = "Şifre zorunludur.")] public string Password { get; set; } = "";
}

public class MemberLoginRequest
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Şifre zorunludur.")] public string Password { get; set; } = "";
}

public class ForgotPasswordRequest
{
    [Required(ErrorMessage = "Kullanıcı adı veya e-posta zorunludur.")] public string Username { get; set; } = "";
}

public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Kullanıcı adı veya e-posta zorunludur.")] public string Username { get; set; } = "";
    [Required(ErrorMessage = "Sıfırlama kodu zorunludur.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "Yeni şifre zorunludur.")] public string NewPassword { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Mevcut şifre zorunludur.")] public string CurrentPassword { get; set; } = "";
    [Required(ErrorMessage = "Yeni şifre zorunludur.")] public string NewPassword { get; set; } = "";
}

// ---------------- Üye profili (yönetici) ----------------
// Status: aktif | pasif | bitiyor | süresi-doldu
public record MemberProfileDto(
    int Id, string Name, string? Phone, bool IsActive,
    DateOnly? MembershipStart, DateOnly? MembershipEnd, int? LessonCredits, bool HasPassword,
    string Status, decimal MonthlyFee);

public record BookingDto(int SessionId, DateOnly Date, string Time, string Lesson, string Room, string Trainer, string Status);

public record MemberDetailDto(
    MemberProfileDto Profile,
    int AttendedCount,
    int CancellationCount,
    IReadOnlyList<string> Lessons,
    IReadOnlyList<BookingDto> Upcoming,
    IReadOnlyList<BookingDto> History,
    IReadOnlyList<DueListItemDto> Payments);

public class MemberProfileRequest
{
    [Required(ErrorMessage = "Üye adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Üye adı 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
    [StringLength(20)] public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly? MembershipStart { get; set; }
    public DateOnly? MembershipEnd { get; set; }
    [Range(0, 1000, ErrorMessage = "Ders hakkı 0-1000 arasında olmalıdır; sınırsız paket için boş bırakın.")]
    public int? LessonCredits { get; set; }
    // Yeni üyede zorunlu; düzenlemede boş bırakılırsa şifre değişmez.
    public string? Password { get; set; }
}

public class SetActiveRequest
{
    [Required(ErrorMessage = "isActive zorunludur.")] public bool? IsActive { get; set; }
}

public class SetPasswordRequest
{
    [Required(ErrorMessage = "Şifre zorunludur.")] public string Password { get; set; } = "";
}

// ---------------- Oturum: katılım ve bekleme listesi ----------------
public record SessionMemberItemDto(int Id, string Name, bool? Attended);
public record WaitlistItemDto(int SessionId, string Session, int MemberId, string MemberName, int Position, DateTimeOffset JoinedAt);

public class AttendanceRequest
{
    // true = katıldı, false = gelmedi, null = işaretlenmedi
    public bool? Attended { get; set; }
}

// ---------------- Üye paneli (api/me) ----------------
public record MeSummaryDto(
    string Name, string StudioName, bool IsActive, DateOnly? MembershipStart, DateOnly? MembershipEnd, int? DaysLeft, int? LessonCredits,
    BookingDto? NextSession, int UpcomingCount, int AttendedCount, int UnreadNotifications, string JourneyHeadline);

// MyStatus: booked | waitlisted | none
public record MeScheduleItemDto(
    int SessionId, DateOnly Date, string Time, string Lesson, string Room, string Trainer,
    int Capacity, int BookedCount, string MyStatus, int? WaitlistPosition, bool IsPast, bool CanCancel);

public record MeBookingsDto(IReadOnlyList<MeScheduleItemDto> Upcoming, IReadOnlyList<BookingDto> History, IReadOnlyList<MeScheduleItemDto> Waitlist);

public record MePaymentsDto(decimal MonthlyFee, decimal TotalPaid, decimal TotalPending, IReadOnlyList<DueListItemDto> Dues);

public record NotificationDto(int Id, int MemberId, string MemberName, string Title, string Body, string Kind,
    DateTimeOffset CreatedAt, bool IsRead);

// ---------------- Pilates Hafıza Haritası ----------------
public record MonthlyCountDto(string Period, int Count);
public record BadgeDto(string Key, string Title, string Description, bool Earned, DateOnly? EarnedAt);
public record GoalDto(int Id, string Title, int? TargetLessons, int Progress, bool Completed, DateOnly? CompletedAt);
public record NoteDto(int Id, string Note, string? Trainer, DateTimeOffset CreatedAt);
public record MilestoneDto(int Target, int Remaining, int Percent, int Previous);
public record MilestoneReachedDto(int Lessons, DateOnly ReachedAt);
public record WeeklyCountDto(DateOnly WeekStart, int Count);

public record JourneyDto(
    int MemberId, string MemberName, DateOnly JourneyStart, int MonthNumber, int TotalAttended, int UpcomingCount,
    IReadOnlyList<MonthlyCountDto> Monthly, IReadOnlyList<BadgeDto> Badges, IReadOnlyList<GoalDto> Goals,
    IReadOnlyList<NoteDto> Notes, MilestoneDto NextMilestone, IReadOnlyList<string> Highlights,
    BookingDto? FirstLesson, IReadOnlyList<MilestoneReachedDto> Milestones, IReadOnlyList<WeeklyCountDto> Weekly,
    int CompletedGoals, int ThisMonth);

public class GoalRequest
{
    [Required(ErrorMessage = "Hedef başlığı zorunludur.")] public string Title { get; set; } = "";
    [Range(1, 1000, ErrorMessage = "Hedef ders sayısı 1-1000 arasında olmalıdır.")] public int? TargetLessons { get; set; }
}

public class GoalStatusRequest
{
    [Required(ErrorMessage = "completed zorunludur.")] public bool? Completed { get; set; }
}

public class NoteRequest
{
    public int? TrainerId { get; set; }
    [Required(ErrorMessage = "Not zorunludur.")] public string Note { get; set; } = "";
}

// ---------------- Akıllı Devamlılık Radarı ----------------
public record RadarRulesDto(int InactiveDays, int ReminderDays, int CancelThreshold, int CancelPeriodDays);
public record RadarItemDto(int MemberId, string Name, string Detail, DateOnly? LastAttended, int Metric,
    DateTimeOffset? LastReminderAt, string SuggestedTitle, string SuggestedMessage);
public record RadarDto(RadarRulesDto Rules, IReadOnlyList<RadarItemDto> Inactive, IReadOnlyList<RadarItemDto> Expiring,
    IReadOnlyList<RadarItemDto> FrequentCancellers);

public class ReminderRequest
{
    [Required(ErrorMessage = "En az bir üye seçin.")] public int[] MemberIds { get; set; } = [];
    [Required(ErrorMessage = "Başlık zorunludur.")] public string Title { get; set; } = "";
    [Required(ErrorMessage = "Mesaj zorunludur.")] public string Message { get; set; } = "";
}

// ---------------- Bildirimler (yönetici) ----------------
public record SendResultDto(int Sent);

public class SendNotificationRequest
{
    public int[]? MemberIds { get; set; }
    public bool AllMembers { get; set; }
    [Required(ErrorMessage = "Başlık zorunludur.")] public string Title { get; set; } = "";
    [Required(ErrorMessage = "Mesaj zorunludur.")] public string Body { get; set; } = "";
}

// ---------------- Stüdyo ayarları ----------------
public record SettingsDto(string StudioName, string Phone, string Address,
    int DueDay, int ReminderDays, int InactiveDays, int CancelThreshold, int CancelWindowHours);

public class SettingsRequest
{
    [Required(ErrorMessage = "Stüdyo adı zorunludur.")] public string StudioName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    [Range(1, 28, ErrorMessage = "Son ödeme günü 1-28 arasında olmalıdır.")] public int DueDay { get; set; } = 10;
    [Range(1, 60, ErrorMessage = "Hatırlatma süresi 1-60 gün olmalıdır.")] public int ReminderDays { get; set; } = 7;
    [Range(3, 180, ErrorMessage = "Devamsızlık eşiği 3-180 gün olmalıdır.")] public int InactiveDays { get; set; } = 14;
    [Range(1, 30, ErrorMessage = "İptal eşiği 1-30 olmalıdır.")] public int CancelThreshold { get; set; } = 3;
    [Range(0, 72, ErrorMessage = "İptal süresi 0-72 saat olmalıdır.")] public int CancelWindowHours { get; set; } = 2;
}

// ---------------- Genel bakış ----------------
public record ExpiringDto(int MemberId, string Name, DateOnly MembershipEnd, int DaysLeft);

public record OverviewDto(
    int Members, int ActiveMembers, int Trainers, int Rooms, int TodaySessionCount,
    decimal TodayRevenue, decimal MonthRevenue,
    IReadOnlyList<ExpiringDto> ExpiringMemberships,
    IReadOnlyList<SessionDto> TodaySessions,
    IReadOnlyList<MemberProfileDto> RecentMembers,
    int PendingReservationCount,
    IReadOnlyList<WaitlistItemDto> PendingReservations);
