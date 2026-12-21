using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Programı listeler; oturum ekleme, güncelleme, silme ve üye–oturum kayıtlarını servise iletir.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/sessions")]
public class SessionsController(SessionService service) : ControllerBase
{
    /// <summary>Bugünün oturumları (İstanbul saatine göre).</summary>
    [HttpGet("getTodaySessions")]
    public ActionResult<IReadOnlyList<TodaySessionDto>> GetToday()
    {
        return Ok(service.GetToday());
    }

    /// <summary>Oturumları tarih, tarih aralığı (from dahil, to hariç) ve salona göre listeler.</summary>
    [HttpGet("getSessions")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<SessionDto>> GetSessions([FromQuery] DateOnly? date, [FromQuery] int? roomId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
        => Ok(service.GetSessions(date, roomId, from, to));

    /// <summary>Tek oturumu getirir.</summary>
    [HttpGet("getSessionById/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<SessionDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    /// <summary>Yeni oturum ekler.</summary>
    [HttpPost("createSession")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<SessionDto> Create(SessionRequest request)
    {
        var session = service.Create(request);
        // 201 yanıtının Location başlığı, yeni oturumun okunabileceği adresi gösterir.
        return CreatedAtAction(nameof(GetById), new { id = session.Id }, session);
    }

    /// <summary>Oturumu günceller. Kapasite kayıtlı üye sayısının altına düşürülemez (409).</summary>
    [HttpPut("updateSession/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<SessionDto> Update(int id, SessionRequest request)
    {
        return Ok(service.Update(id, request));
    }

    /// <summary>(EKLENDİ) Oturumu ve yalnızca bu oturuma ait üye kayıtlarını siler.</summary>
    [HttpDelete("deleteSession/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Delete(int id)
    {
        service.DeleteSession(id);
        return NoContent();
    }

    /// <summary>(EKLENDİ) Oturuma kayıtlı üyeleri ve doluluğu getirir.</summary>
    [HttpGet("getSessionMembers/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<SessionMembersDto> GetMembers(int id) => Ok(service.GetMembers(id));

    /// <summary>(EKLENDİ) Üyeyi oturuma kaydeder. Oturum doluysa veya üye zaten kayıtlıysa 409 döner.</summary>
    [HttpPost("addSessionMember/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<SessionMembersDto> AddMember(int id, SessionMemberRequest request) => Ok(service.AddMember(id, request));

    /// <summary>(EKLENDİ) Yanlış üye–oturum kaydını kaldırır; üye ve oturum silinmez.</summary>
    [HttpDelete("removeSessionMember/{id:int}/{memberId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RemoveMember(int id, int memberId)
    {
        service.RemoveMember(id, memberId);
        return NoContent();
    }

    /// <summary>(EKLENDİ) Katılımı işaretler: true = katıldı, false = gelmedi, null = işaretlenmedi.</summary>
    [HttpPatch("setAttendance/{id:int}/{memberId:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<SessionMembersDto> SetAttendance(int id, int memberId, AttendanceRequest request) =>
        Ok(service.SetAttendance(id, memberId, request));

    /// <summary>(EKLENDİ) Oturumun bekleme listesi (sıra numarasıyla).</summary>
    [HttpGet("getWaitlist/{id:int}")]
    public ActionResult<IReadOnlyList<WaitlistItemDto>> GetWaitlist(int id) => Ok(service.GetWaitlist(id));

    /// <summary>(EKLENDİ) Üyeyi dolu oturumun bekleme listesine ekler. Boş yer varsa 409 (doğrudan kayıt yapılmalı).</summary>
    [HttpPost("addToWaitlist/{id:int}")]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<IReadOnlyList<WaitlistItemDto>> AddToWaitlist(int id, SessionMemberRequest request) =>
        Ok(service.AddToWaitlist(id, request));

    /// <summary>(EKLENDİ) Üyeyi bekleme listesinden çıkarır.</summary>
    [HttpDelete("removeFromWaitlist/{id:int}/{memberId:int}")]
    public IActionResult RemoveFromWaitlist(int id, int memberId)
    {
        service.RemoveFromWaitlist(id, memberId);
        return NoContent();
    }
}
