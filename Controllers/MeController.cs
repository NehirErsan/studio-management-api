using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Üye paneli uçları. Yalnızca "Member" rolü erişir (yönetici bile çağıramaz: 403).
// Üye numarası adreste YOK; her zaman giriş çerezinden okunur (MemberId). Başka üyenin verisi istenemez.
[ApiController]
[Route("api/me")]
[Authorize(Roles = AuthService.MemberRole)]
public class MeController(MeService me, AuthService auth) : ControllerBase
{
    private int MemberId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Hoş geldin özeti: sonraki ders, kalan ders hakkı, üyelik bitişi, okunmamış bildirim.</summary>
    [HttpGet("getSummary")]
    public ActionResult<MeSummaryDto> GetSummary() => Ok(me.GetSummary(MemberId));

    /// <summary>Rezervasyon takvimi (from dahil, to hariç; varsayılan bu hafta).</summary>
    [HttpGet("getSchedule")]
    public ActionResult<IReadOnlyList<MeScheduleItemDto>> GetSchedule([FromQuery] DateOnly? from, [FromQuery] DateOnly? to) =>
        Ok(me.GetSchedule(MemberId, from, to));

    /// <summary>Yaklaşan rezervasyonlarım, ders geçmişim ve bekleme listelerim.</summary>
    [HttpGet("getBookings")]
    public ActionResult<MeBookingsDto> GetBookings() => Ok(me.GetBookings(MemberId));

    /// <summary>Derse rezervasyon. Dolu / aynı saatte başka ders / ders hakkı yok → 409.</summary>
    [HttpPost("bookSession/{sessionId:int}")]
    public ActionResult<MeScheduleItemDto> Book(int sessionId) => Ok(me.Book(MemberId, sessionId));

    /// <summary>Rezervasyonu iptal eder (ders saatine iptal süresinden az kaldıysa 409). Ders hakkı iade edilir.</summary>
    [HttpDelete("cancelBooking/{sessionId:int}")]
    public IActionResult Cancel(int sessionId) { me.Cancel(MemberId, sessionId); return NoContent(); }

    /// <summary>Dolu dersin bekleme listesine katılır.</summary>
    [HttpPost("joinWaitlist/{sessionId:int}")]
    public ActionResult<MeScheduleItemDto> JoinWaitlist(int sessionId) => Ok(me.JoinWaitlist(MemberId, sessionId));

    /// <summary>Bekleme listesinden çıkar.</summary>
    [HttpDelete("leaveWaitlist/{sessionId:int}")]
    public IActionResult LeaveWaitlist(int sessionId) { me.LeaveWaitlist(MemberId, sessionId); return NoContent(); }

    /// <summary>Ödeme bilgilerim (aidat geçmişi, ödendi / bekliyor / gecikti).</summary>
    [HttpGet("getPayments")]
    public ActionResult<MePaymentsDto> GetPayments() => Ok(me.GetPayments(MemberId));

    /// <summary>Bildirimlerim.</summary>
    [HttpGet("getNotifications")]
    public ActionResult<IReadOnlyList<NotificationDto>> GetNotifications() => Ok(me.GetNotifications(MemberId));

    /// <summary>Bildirimi okundu yapar.</summary>
    [HttpPatch("markNotificationRead/{id:int}")]
    public IActionResult MarkRead(int id) { me.MarkRead(MemberId, id); return NoContent(); }

    /// <summary>Tüm bildirimleri okundu yapar.</summary>
    [HttpPatch("markAllNotificationsRead")]
    public IActionResult MarkAllRead() { me.MarkRead(MemberId, null); return NoContent(); }

    /// <summary>Pilates Hafıza Haritası (kişisel gelişim sayfam).</summary>
    [HttpGet("getJourney")]
    public ActionResult<JourneyDto> GetJourney() => Ok(me.GetJourney(MemberId));

    /// <summary>Şifremi değiştir.</summary>
    [HttpPut("changePassword")]
    public ActionResult<MessageDto> ChangePassword(ChangePasswordRequest request) => Ok(auth.ChangeMemberPassword(MemberId, request));
}
