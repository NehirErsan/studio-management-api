using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Akıllı Devamlılık Radarı. Tahmin yapmaz; yalnızca gerçek ders, rezervasyon ve iptal kayıtlarına bakar:
//  1) Uzun süredir derse katılmayanlar  (son katılım > Ayarlar'daki devamsızlık eşiği)
//  2) Üyeliği bitmek üzere olanlar       (bitiş tarihi ≤ hatırlatma süresi; son 7 günde bitenler de dahil)
//  3) Sık iptal edenler                  (son 30 günde üyenin kendi iptalleri ≥ iptal eşiği)
public class RadarService(IStudioRepository studio, IPlatformRepository platform, SettingsService settings,
    NotificationService notifications, StudioClock clock)
{
    private const int CancelPeriodDays = 30;
    private static readonly CultureInfo Turkish = new("tr-TR");

    public RadarDto GetRadar()
    {
        var rules = settings.Get();
        var today = clock.Today;
        var now = clock.ToLocal(clock.UtcNow);
        var activity = platform.GetMemberActivity(now, clock.UtcNow.AddDays(-CancelPeriodDays)).ToDictionary(a => a.MemberId);
        var profiles = platform.GetProfiles().ToDictionary(p => p.MemberId);
        var members = studio.GetMembers();

        List<RadarItemDto> inactive = [], expiring = [], cancellers = [];
        foreach (var member in members)
        {
            var profile = profiles.GetValueOrDefault(member.Id);
            if (profile is { IsActive: false }) continue;   // pasif üyeler takip dışı
            var act = activity.GetValueOrDefault(member.Id);
            var last = act?.LastAttended;
            var firstName = member.Name.Split(' ')[0];
            DateTimeOffset? LastReminder() => platform.LastNotificationAt(member.Id, "radar");

            // 1) Devamsızlık
            var since = last ?? profile?.MembershipStart ?? (profile?.CreatedAt is { } c ? DateOnly.FromDateTime(clock.ToLocal(c)) : null);
            if (since is { } reference && today.DayNumber - reference.DayNumber > rules.InactiveDays)
            {
                var days = today.DayNumber - reference.DayNumber;
                inactive.Add(new RadarItemDto(member.Id, member.Name,
                    last is null ? $"Hiç derse katılmadı · üyelik {days} gün önce başladı" : $"Son katılım {last:dd.MM.yyyy} · {days} gün önce",
                    last, days, LastReminder(), "Sizi özledik",
                    $"Merhaba {firstName}, bir süredir stüdyomuzda göremedik. Size uygun bir dersi birlikte planlamak isteriz; haftalık programdan kolayca rezervasyon yapabilirsiniz."));
            }

            // 2) Üyelik bitişi
            if (profile?.MembershipEnd is { } end)
            {
                var left = end.DayNumber - today.DayNumber;
                if (left <= rules.ReminderDays && left >= -7)
                    expiring.Add(new RadarItemDto(member.Id, member.Name,
                        left < 0 ? $"Üyelik {-left} gün önce bitti ({end:dd.MM.yyyy})" : left == 0 ? "Üyelik bugün bitiyor" : $"Üyelik {left} gün sonra bitiyor ({end:dd.MM.yyyy})",
                        last, left, LastReminder(), "Üyeliğinizi yenileyelim mi?",
                        $"Merhaba {firstName}, üyeliğiniz {end.ToString("d MMMM", Turkish)} tarihinde {(left < 0 ? "sona erdi" : "sona eriyor")}. Pilates yolculuğunuza ara vermeden devam etmek için sizi stüdyomuzda bekliyoruz."));
            }

            // 3) Sık iptal
            if (act is { CancellationsSince: var count } && count >= rules.CancelThreshold)
                cancellers.Add(new RadarItemDto(member.Id, member.Name, $"Son {CancelPeriodDays} günde {count} rezervasyon iptali",
                    last, count, LastReminder(), "Size daha uygun saatler bulalım",
                    $"Merhaba {firstName}, son zamanlarda bazı derslerinizi iptal etmek zorunda kaldığınızı gördük. Programınıza daha uygun saatleri birlikte bulmak isteriz."));
        }
        return new RadarDto(new RadarRulesDto(rules.InactiveDays, rules.ReminderDays, rules.CancelThreshold, CancelPeriodDays),
            inactive.OrderByDescending(x => x.Metric).ToArray(), expiring.OrderBy(x => x.Metric).ToArray(),
            cancellers.OrderByDescending(x => x.Metric).ToArray());
    }

    public SendResultDto SendReminders(ReminderRequest request) =>
        notifications.SendMany(request.MemberIds ?? [], request.Title, request.Message, "radar");
}
