using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Yönetici Genel Bakış ekranı: sayılar, bugünkü/aylık gelir, yaklaşan üyelik bitişleri,
// bugünkü program, son eklenen üyeler ve bekleyen rezervasyonlar (bekleme listesi) tek istekte.
public class OverviewService(IStudioRepository studio, IPlatformRepository platform, SessionService sessions,
    MemberProfileService profiles, StudioClock clock)
{
    public OverviewDto Get()
    {
        var today = clock.Today;
        var members = profiles.GetProfiles();
        var dayStart = clock.StartOfDayUtc(today);
        var monthStart = clock.StartOfDayUtc(new DateOnly(today.Year, today.Month, 1));
        var todaySessions = sessions.GetSessions(today, null);

        var expiring = members.Where(m => m.IsActive && m.MembershipEnd is { } end
                                          && end.DayNumber - today.DayNumber is >= 0 and <= 14)
            .Select(m => new ExpiringDto(m.Id, m.Name, m.MembershipEnd!.Value, m.MembershipEnd.Value.DayNumber - today.DayNumber))
            .OrderBy(x => x.DaysLeft).Take(6).ToArray();

        var waitlist = sessions.GetWaitlistFrom(today);
        return new OverviewDto(members.Count, members.Count(m => m.IsActive), studio.GetTrainers().Count, studio.GetRooms().Count,
            todaySessions.Count, platform.GetCollected(dayStart, clock.StartOfDayUtc(today.AddDays(1))),
            platform.GetCollected(monthStart, clock.StartOfDayUtc(new DateOnly(today.Year, today.Month, 1).AddMonths(1))),
            expiring, todaySessions, members.OrderByDescending(m => m.Id).Take(5).ToArray(), waitlist.Count, waitlist.Take(6).ToArray());
    }
}
