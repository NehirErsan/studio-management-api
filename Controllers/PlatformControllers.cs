using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Yönetici paneli uçları. Hepsi yalnızca "Admin" rolüne açıktır; üye çağırırsa 403, oturum yoksa 401.

/// <summary>Üye profilleri: iletişim, aktif/pasif, üyelik tarihleri, ders hakkı, giriş şifresi.</summary>
[ApiController]
[Route("api/member-profiles")]
[Authorize(Roles = AuthService.AdminRole)]
public class MemberProfilesController(MemberProfileService profiles) : ControllerBase
{
    /// <summary>Tüm üyelerin profil özetleri.</summary>
    [HttpGet("getProfiles")]
    public ActionResult<IReadOnlyList<MemberProfileDto>> GetProfiles() => Ok(profiles.GetProfiles());

    /// <summary>Profil kartı: ders geçmişi, yaklaşan dersler, ödeme geçmişi.</summary>
    [HttpGet("getProfile/{id:int}")]
    public ActionResult<MemberDetailDto> GetProfile(int id) => Ok(profiles.GetDetail(id));

    /// <summary>Yeni üyeyi profil ve giriş şifresiyle birlikte ekler.</summary>
    [HttpPost("createMember")]
    public ActionResult<MemberProfileDto> Create(MemberProfileRequest request)
    {
        var created = profiles.Create(request);
        return Created($"/api/member-profiles/getProfile/{created.Id}", created);
    }

    /// <summary>Profili günceller. Şifre boş bırakılırsa değişmez.</summary>
    [HttpPut("updateProfile/{id:int}")]
    public ActionResult<MemberProfileDto> Update(int id, MemberProfileRequest request) => Ok(profiles.Update(id, request));

    /// <summary>Üyeyi aktif / pasif yapar.</summary>
    [HttpPatch("setActive/{id:int}")]
    public ActionResult<MemberProfileDto> SetActive(int id, SetActiveRequest request) => Ok(profiles.SetActive(id, request));

    /// <summary>Üyenin giriş şifresini sıfırlar.</summary>
    [HttpPut("setPassword/{id:int}")]
    public ActionResult<MessageDto> SetPassword(int id, SetPasswordRequest request) => Ok(profiles.SetPassword(id, request));
}

/// <summary>Pilates Hafıza Haritası: yolculuk özeti, kişisel hedefler ve eğitmen notları.</summary>
[ApiController]
[Route("api/journey")]
[Authorize(Roles = AuthService.AdminRole)]
public class JourneyController(JourneyService journey) : ControllerBase
{
    [HttpGet("getJourney/{memberId:int}")]
    public ActionResult<JourneyDto> Get(int memberId) => Ok(journey.GetJourney(memberId));

    [HttpPost("addGoal/{memberId:int}")]
    public ActionResult<GoalDto> AddGoal(int memberId, GoalRequest request) => Ok(journey.AddGoal(memberId, request));

    [HttpPatch("setGoalCompleted/{goalId:int}")]
    public IActionResult SetGoalCompleted(int goalId, GoalStatusRequest request) { journey.SetGoalCompleted(goalId, request); return NoContent(); }

    [HttpDelete("deleteGoal/{goalId:int}")]
    public IActionResult DeleteGoal(int goalId) { journey.DeleteGoal(goalId); return NoContent(); }

    [HttpPost("addNote/{memberId:int}")]
    public ActionResult<NoteDto> AddNote(int memberId, NoteRequest request) => Ok(journey.AddNote(memberId, request));

    [HttpDelete("deleteNote/{noteId:int}")]
    public IActionResult DeleteNote(int noteId) { journey.DeleteNote(noteId); return NoContent(); }
}

/// <summary>Akıllı Devamlılık Radarı ve nazik hatırlatma gönderimi.</summary>
[ApiController]
[Route("api/radar")]
[Authorize(Roles = AuthService.AdminRole)]
public class RadarController(RadarService radar) : ControllerBase
{
    [HttpGet("getRadar")]
    public ActionResult<RadarDto> Get() => Ok(radar.GetRadar());

    [HttpPost("sendReminders")]
    public ActionResult<SendResultDto> Send(ReminderRequest request) => Ok(radar.SendReminders(request));
}

/// <summary>Bildirimler: gönderilenler, yeni duyuru, otomatik hatırlatmalar, e-posta durumu.</summary>
[ApiController]
[Route("api/notifications")]
[Authorize(Roles = AuthService.AdminRole)]
public class NotificationsController(NotificationService notifications) : ControllerBase
{
    [HttpGet("getNotifications")]
    public ActionResult<IReadOnlyList<NotificationDto>> Get([FromQuery] int? memberId) => Ok(notifications.GetAll(memberId));

    [HttpPost("sendNotification")]
    public ActionResult<SendResultDto> Send(SendNotificationRequest request) => Ok(notifications.SendFromAdmin(request));

    /// <summary>Üyelik bitişi ve geciken aidat hatırlatmalarını hemen çalıştırır (aynı konu için ikinci kez gönderilmez).</summary>
    [HttpPost("runReminders")]
    public ActionResult<MessageDto> Run() => Ok(new MessageDto($"{notifications.RunAutomaticReminders()} yeni hatırlatma oluşturuldu."));

    [HttpGet("getEmailStatus")]
    public ActionResult<EmailStatusDto> EmailStatus() => Ok(notifications.GetEmailStatus());
}

/// <summary>Stüdyo ayarları.</summary>
[ApiController]
[Route("api/settings")]
[Authorize(Roles = AuthService.AdminRole)]
public class SettingsController(SettingsService settings) : ControllerBase
{
    [HttpGet("getSettings")]
    public ActionResult<SettingsDto> Get() => Ok(settings.Get());

    [HttpPut("updateSettings")]
    public ActionResult<SettingsDto> Update(SettingsRequest request) => Ok(settings.Update(request));
}

/// <summary>Yönetici Genel Bakış ekranının tüm verisi.</summary>
[ApiController]
[Route("api/overview")]
[Authorize(Roles = AuthService.AdminRole)]
public class OverviewController(OverviewService overview) : ControllerBase
{
    [HttpGet("getOverview")]
    public ActionResult<OverviewDto> Get() => Ok(overview.Get());
}
