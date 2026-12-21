using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Üye paneli. Tüm metotlar üye kimliğini controller'dan, yani GİRİŞ ÇEREZİNDEN alır;
// adres veya gövdeden gelen bir üye numarası hiçbir zaman kullanılmaz. Böylece üye yalnızca kendi verisini görür.
public class MeService(
    IStudioRepository studio, IPlatformRepository platform, BookingService booking, JourneyService journey,
    MembershipFeeService fees, NotificationService notifications, SettingsService settings, StudioClock clock)
{
    public MeSummaryDto GetSummary(int memberId)
    {
        var member = studio.GetMember(memberId) ?? throw new KeyNotFoundException("Üye bulunamadı.");
        var profile = platform.GetProfile(memberId);
        var names = StudioNames.Load(studio);
        var now = NowLocal;
        var bookings = platform.GetMemberBookings(memberId);
        var next = bookings.Where(b => b.Date.ToDateTime(b.Time) > now).OrderBy(b => b.Date).ThenBy(b => b.Time).FirstOrDefault();
        var map = journey.GetJourney(memberId);
        int? daysLeft = profile.MembershipEnd is { } end ? end.DayNumber - clock.Today.DayNumber : null;
        return new MeSummaryDto(member.Name, settings.Get().StudioName, profile.IsActive, profile.MembershipStart, profile.MembershipEnd, daysLeft,
            profile.LessonCredits, next is null ? null : names.Booking(next, "yaklasan"),
            bookings.Count(b => b.Date.ToDateTime(b.Time) > now), map.TotalAttended, platform.CountUnread(memberId),
            string.Join(" ", map.Highlights));
    }

    // Rezervasyon takvimi: seçilen aralıktaki tüm dersler + üyenin her dersteki durumu.
    public IReadOnlyList<MeScheduleItemDto> GetSchedule(int memberId, DateOnly? from, DateOnly? to)
    {
        var start = from ?? StudioClock.StartOfWeek(clock.Today);
        var end = to ?? start.AddDays(7);
        if (end <= start || end.DayNumber - start.DayNumber > 62)
            throw new ValidationException("Tarih aralığı geçersiz: 'to', 'from' tarihinden sonra olmalı ve aralık 62 günü geçmemelidir.");
        var sessions = studio.GetSessions(null, null, start, end);
        return ToItems(memberId, sessions.Select(s => s.Id).ToArray());
    }

    public MeBookingsDto GetBookings(int memberId)
    {
        var names = StudioNames.Load(studio);
        var now = NowLocal;
        var bookings = platform.GetMemberBookings(memberId);
        var upcoming = ToItems(memberId, bookings.Where(b => b.Date.ToDateTime(b.Time) > now).Select(b => b.SessionId).ToArray());
        var history = bookings.Where(b => b.Date.ToDateTime(b.Time) <= now).Reverse()
            .Select(b => names.Booking(b, b.Attended == false ? "gelmedi" : "katildi")).ToArray();
        var waitlist = ToItems(memberId, platform.GetMemberWaitlist(memberId).Select(w => w.SessionId).ToArray())
            .Where(x => !x.IsPast).ToArray();
        return new MeBookingsDto(upcoming, history, waitlist);
    }

    public MeScheduleItemDto Book(int memberId, int sessionId)
    {
        booking.Reserve(sessionId, memberId, byMember: true);
        return ToItems(memberId, [sessionId]).Single();
    }

    public void Cancel(int memberId, int sessionId) => booking.Cancel(sessionId, memberId, byMember: true);

    public MeScheduleItemDto JoinWaitlist(int memberId, int sessionId)
    {
        booking.JoinWaitlist(sessionId, memberId, byMember: true);
        return ToItems(memberId, [sessionId]).Single();
    }

    public void LeaveWaitlist(int memberId, int sessionId) => booking.LeaveWaitlist(sessionId, memberId);

    public MePaymentsDto GetPayments(int memberId)
    {
        var member = studio.GetMember(memberId) ?? throw new KeyNotFoundException("Üye bulunamadı.");
        var dues = fees.GetDues(null, null, memberId);
        return new MePaymentsDto(member.MonthlyFee, dues.Where(d => d.IsPaid).Sum(d => d.Amount), dues.Where(d => !d.IsPaid).Sum(d => d.Amount), dues);
    }

    public IReadOnlyList<NotificationDto> GetNotifications(int memberId) => notifications.GetAll(memberId, 100);

    public void MarkRead(int memberId, int? notificationId)
    {
        if (!platform.MarkRead(memberId, notificationId)) throw new KeyNotFoundException("Bildirim bulunamadı.");
    }

    public JourneyDto GetJourney(int memberId) => journey.GetJourney(memberId);

    private IReadOnlyList<MeScheduleItemDto> ToItems(int memberId, IReadOnlyCollection<int> sessionIds)
    {
        var names = StudioNames.Load(studio);
        var counts = studio.GetBookingCounts(sessionIds);
        var mine = platform.GetMemberBookings(memberId).Select(b => b.SessionId).ToHashSet();
        var waiting = platform.GetMemberWaitlist(memberId).Select(w => w.SessionId).ToHashSet();
        var window = TimeSpan.FromHours(settings.Get().CancelWindowHours);
        var now = NowLocal;
        return sessionIds.Distinct().Select(studio.GetSession).Where(s => s is not null).Select(s => s!)
            .OrderBy(s => s.Date).ThenBy(s => s.Time)
            .Select(s =>
            {
                var starts = BookingService.Starts(s);
                var status = mine.Contains(s.Id) ? "booked" : waiting.Contains(s.Id) ? "waitlisted" : "none";
                int? position = status == "waitlisted"
                    ? platform.GetWaitlist(s.Id).ToList().FindIndex(w => w.MemberId == memberId) + 1 : null;
                return new MeScheduleItemDto(s.Id, s.Date, s.Time.ToString("HH.mm", CultureInfo.InvariantCulture),
                    names.Lessons.GetValueOrDefault(s.LessonTypeId, "Ders"), names.Rooms.GetValueOrDefault(s.RoomId, "Salon"),
                    names.Trainers.GetValueOrDefault(s.TrainerId, "Eğitmen"), s.Capacity, counts.GetValueOrDefault(s.Id), status, position,
                    starts <= now, status == "booked" && starts - now >= window);
            }).ToArray();
    }

    private DateTime NowLocal => clock.ToLocal(clock.UtcNow);
}
