using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Rezervasyon kuralları tek yerde: hem yönetici (Ders Programı → Üyeler) hem üye paneli bu servisi kullanır.
//  • Kontenjan aşılamaz              • Aynı saatte iki derse kayıt olunamaz
//  • Ders hakkı bitmişse kayıt olmaz  • Pasif ya da süresi dolmuş üye kayıt yaptıramaz
//  • Dolu derste bekleme listesi; yer açılınca sıradaki üye otomatik derse alınır ve bildirim gider
//  • Üye, ders saatine "iptal süresi"nden (ayarlar) az kala iptal edemez; iptal edilen ders hakkı iade edilir
public class BookingService(
    IStudioRepository studio, IPlatformRepository platform, NotificationService notifications,
    SettingsService settings, StudioClock clock)
{
    public void Reserve(int sessionId, int memberId, bool byMember)
    {
        var session = studio.GetSession(sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
        var member = studio.GetMember(memberId) ?? throw new ValidationException("Seçilen üye mevcut değil.");
        CheckMembership(memberId, session.Date, byMember);
        if (byMember && Starts(session) <= NowLocal) throw new ConflictException("Başlamış veya geçmiş bir derse rezervasyon yapılamaz.");
        var result = platform.TryReserve(sessionId, memberId);
        switch (result)
        {
            case ReserveResult.Booked: return;
            case ReserveResult.SessionNotFound: throw new KeyNotFoundException("Oturum bulunamadı.");
            case ReserveResult.AlreadyBooked: throw new ConflictException($"{member.Name} bu oturuma zaten kayıtlı.");
            case ReserveResult.TimeConflict: throw new ConflictException($"{member.Name} aynı saatte başka bir derse kayıtlı. Bir üye aynı saatte iki derse katılamaz.");
            case ReserveResult.NoCredit: throw new ConflictException($"{member.Name} için kalan ders hakkı yok. Önce ders hakkı tanımlayın.");
            case ReserveResult.Full:
                throw new ConflictException(byMember
                    ? $"Ders dolu (kontenjan {session.Capacity}). Bekleme listesine katılabilirsiniz; yer açılırsa otomatik olarak derse alınırsınız."
                    : $"Oturum dolu (kapasite {session.Capacity}). Kapasiteyi artırın veya üyeyi bekleme listesine ekleyin.");
        }
    }

    // byMember=false: yönetici yanlış kaydı kaldırır (her zaman yapılabilir).
    public void Cancel(int sessionId, int memberId, bool byMember)
    {
        var session = studio.GetSession(sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
        var future = Starts(session) > NowLocal;
        if (byMember)
        {
            if (!future) throw new ConflictException("Geçmiş bir dersin rezervasyonu iptal edilemez.");
            var window = settings.Get().CancelWindowHours;
            if (Starts(session) - NowLocal < TimeSpan.FromHours(window))
                throw new ConflictException($"Ders saatine {window} saatten az kaldığı için çevrim içi iptal yapılamaz. Lütfen stüdyoyu arayın.");
        }
        if (!platform.ReleaseReservation(sessionId, memberId, byMember, refund: future))
            throw new KeyNotFoundException("Bu üyenin bu oturumda kaydı bulunamadı.");
        if (future) PromoteWaitlist(sessionId);
    }

    public int JoinWaitlist(int sessionId, int memberId, bool byMember)
    {
        var session = studio.GetSession(sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
        CheckMembership(memberId, session.Date, byMember);
        if (Starts(session) <= NowLocal) throw new ConflictException("Geçmiş bir ders için bekleme listesine girilemez.");
        var bookings = studio.GetSessionBookings(sessionId);
        if (bookings.Any(b => b.MemberId == memberId)) throw new ConflictException("Bu derse zaten kayıtlısınız.");
        if (bookings.Count < session.Capacity) throw new ConflictException("Derste boş yer var; bekleme listesi yerine doğrudan rezervasyon yapın.");
        if (!platform.AddToWaitlist(sessionId, memberId)) throw new ConflictException("Zaten bu dersin bekleme listesindesiniz.");
        return platform.GetWaitlist(sessionId).ToList().FindIndex(w => w.MemberId == memberId) + 1;
    }

    public void LeaveWaitlist(int sessionId, int memberId)
    {
        if (!platform.RemoveFromWaitlist(sessionId, memberId)) throw new KeyNotFoundException("Bekleme listesinde kaydınız bulunamadı.");
    }

    // Boşalan yere bekleme listesindeki ilk uygun üye alınır (ders hakkı yoksa veya saati çakışıyorsa sıradakine geçilir).
    public void PromoteWaitlist(int sessionId)
    {
        var session = studio.GetSession(sessionId);
        if (session is null || Starts(session) <= NowLocal) return;
        foreach (var entry in platform.GetWaitlist(sessionId))
        {
            var result = platform.TryReserve(sessionId, entry.MemberId);
            if (result == ReserveResult.Full) return;
            if (result == ReserveResult.AlreadyBooked) { platform.RemoveFromWaitlist(sessionId, entry.MemberId); continue; }
            if (result != ReserveResult.Booked) continue;
            notifications.Send(entry.MemberId, "Bekleme listesinden derse alındınız",
                $"{Label(session)} dersinde yer açıldı ve rezervasyonunuz oluşturuldu. İyi dersler!", "rezervasyon");
            if (studio.GetSessionBookings(sessionId).Count >= session.Capacity) return;
        }
    }

    // Oturum silinmeden önce: gelecekteki rezervasyonların ders hakkı iade edilir ve üyelere bilgi verilir.
    public void BeforeSessionDeleted(int sessionId)
    {
        var session = studio.GetSession(sessionId);
        if (session is null || Starts(session) <= NowLocal) return;
        foreach (var booking in studio.GetSessionBookings(sessionId))
        {
            platform.RefundCredit(booking.MemberId);
            notifications.Send(booking.MemberId, "Dersiniz iptal edildi",
                $"{Label(session)} dersi stüdyo tarafından iptal edildi. Ders hakkınız iade edildi.", "rezervasyon");
        }
    }

    private void CheckMembership(int memberId, DateOnly sessionDate, bool byMember)
    {
        var profile = platform.GetProfile(memberId);
        var who = byMember ? "Üyeliğiniz" : "Üyenin üyeliği";
        if (!profile.IsActive) throw new ConflictException($"{who} pasif durumda. Rezervasyon yapılamaz.");
        if (profile.MembershipEnd is { } end && sessionDate > end)
            throw new ConflictException($"{who} {end:dd.MM.yyyy} tarihinde bitiyor; bu tarihten sonraki derslere kayıt yapılamaz.");
    }

    private DateTime NowLocal => clock.ToLocal(clock.UtcNow);
    public static DateTime Starts(Session session) => session.Date.ToDateTime(session.Time);
    public string Label(Session session)
    {
        var lesson = studio.GetLessonType(session.LessonTypeId)?.Name ?? "Ders";
        return $"{session.Date.ToString("d MMMM dddd", new CultureInfo("tr-TR"))} {session.Time:HH\\.mm} {lesson}";
    }
}
