using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Üyelere bildirim gönderir: uygulama içi kayıt + (ayarlıysa) e-posta.
// Otomatik hatırlatmalar: üyeliği bitmek üzere olanlar ve son ödeme günü geçmiş aidatlar.
// dedupe anahtarı sayesinde aynı konu için ikinci hatırlatma gönderilmez.
public class NotificationService(
    IStudioRepository studio, IPlatformRepository platform, EmailSender email, SettingsService settings, StudioClock clock)
{
    public bool EmailConfigured => email.IsConfigured;
    public EmailStatusDto GetEmailStatus() => new(email.IsConfigured, email.FromAddress);

    // Tek üyeye bildirim. Dönen true: bildirim oluşturuldu; e-posta durumu kayda yazılır.
    public (bool Sent, bool Emailed) Send(int memberId, string title, string body, string kind, string? dedupeKey = null)
    {
        var item = platform.AddNotification(memberId, title, body, kind, dedupeKey);
        if (item is null) return (false, false);
        var status = email.Send(platform.GetProfile(memberId).Email, $"{settings.Get().StudioName} · {title}", body);
        platform.SetEmailStatus(item.Id, status);
        return (true, status == "gonderildi");
    }

    public SendResultDto SendMany(IEnumerable<int> memberIds, string title, string body, string kind)
    {
        var cleanTitle = InputRules.Text(title, "Başlık", 2, 120);
        var cleanBody = InputRules.Text(body, "Mesaj", 2, 1000);
        var known = studio.GetMembers().Select(m => m.Id).ToHashSet();
        var targets = memberIds.Distinct().ToArray();
        if (targets.Length == 0) throw new ValidationException("En az bir üye seçin.");
        if (targets.Any(id => !known.Contains(id))) throw new ValidationException("Seçilen üyelerden biri bulunamadı.");
        int sent = 0, emailed = 0;
        foreach (var id in targets)
        {
            var (ok, mailed) = Send(id, cleanTitle, cleanBody, kind);
            if (ok) sent++;
            if (mailed) emailed++;
        }
        return new SendResultDto(sent, emailed, email.IsConfigured);
    }

    public SendResultDto SendFromAdmin(SendNotificationRequest request)
    {
        var ids = request.AllMembers ? studio.GetMembers().Select(m => m.Id) : request.MemberIds ?? [];
        return SendMany(ids, request.Title, request.Body, "duyuru");
    }

    public IReadOnlyList<NotificationDto> GetAll(int? memberId, int limit = 200)
    {
        var names = studio.GetMembers().ToDictionary(m => m.Id, m => m.Name);
        return platform.GetNotifications(memberId, limit).Select(n => new NotificationDto(n.Id, n.MemberId,
            names.GetValueOrDefault(n.MemberId, $"Üye #{n.MemberId}"), n.Title, n.Body, n.Kind, n.CreatedAt, n.ReadAt is not null,
            n.EmailStatus)).ToArray();
    }

    // Otomatik hatırlatmalar (arka plan görevi ve "Şimdi çalıştır" düğmesi aynı metodu kullanır).
    public int RunAutomaticReminders()
    {
        var rules = settings.Get();
        var today = clock.Today;
        var names = studio.GetMembers().ToDictionary(m => m.Id, m => m.Name);
        var created = 0;
        foreach (var profile in platform.GetProfiles())
        {
            if (!names.ContainsKey(profile.MemberId) || !profile.IsActive || profile.MembershipEnd is not { } end) continue;
            var daysLeft = end.DayNumber - today.DayNumber;
            if (daysLeft < 0 || daysLeft > rules.ReminderDays) continue;
            var when = daysLeft == 0 ? "bugün" : $"{daysLeft} gün sonra ({end.ToString("d MMMM", new CultureInfo("tr-TR"))})";
            if (Send(profile.MemberId, "Üyeliğiniz yakında bitiyor",
                    $"Merhaba {names[profile.MemberId]}, üyeliğiniz {when} sona eriyor. Derslerinize kesintisiz devam etmek için stüdyomuzla iletişime geçebilirsiniz.",
                    "uyelik-bitis", $"uyelik-bitis:{profile.MemberId}:{end:yyyy-MM-dd}").Sent) created++;
        }
        foreach (var due in studio.GetDues(null, false, null))
        {
            if (!names.ContainsKey(due.MemberId)) continue;
            var dueDate = DueDate(due.Period, rules.DueDay);
            if (today <= dueDate) continue;
            if (Send(due.MemberId, "Aidat ödemesi gecikti",
                    $"Merhaba {names[due.MemberId]}, {due.Period} dönemi aidatınızın son ödeme tarihi {dueDate:dd.MM.yyyy} idi. Ödemenizi stüdyomuzda yapabilirsiniz.",
                    "aidat-gecikti", $"aidat-gecikti:{due.MemberId}:{due.Period}").Sent) created++;
        }
        return created;
    }

    // Dönemin son ödeme günü (ör. 2026-12 + gün 10 → 10.12.2026).
    public static DateOnly DueDate(string period, int dueDay)
    {
        var first = DateOnly.ParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return first.AddDays(Math.Min(dueDay, DateTime.DaysInMonth(first.Year, first.Month)) - 1);
    }
}

// (EKLENDİ) Otomatik hatırlatmaları açılıştan kısa süre sonra ve ardından 6 saatte bir çalıştırır.
public class ReminderBackgroundService(IServiceScopeFactory scopes, ILogger<ReminderBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); } catch (TaskCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var created = scope.ServiceProvider.GetRequiredService<NotificationService>().RunAutomaticReminders();
                if (created > 0) logger.LogInformation("Otomatik hatırlatma: {Count} bildirim oluşturuldu.", created);
            }
            catch (Exception error)
            {
                logger.LogWarning("Otomatik hatırlatma çalışamadı: {Type}", error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromHours(6), stoppingToken); } catch (TaskCanceledException) { return; }
        }
    }
}
