using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Üye, ders kaydı ve aidat isteklerini ilgili servislere yönlendirir.
// Controller iş kuralı içermez: isteği alır, servisi çağırır, HTTP yanıtını döndürür.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/members")]
public class MembersController(
    MemberService members,
    MemberLessonService lessons,
    MembershipFeeService fees) : ControllerBase
{
    /// <summary>Tüm üyeleri listeler.</summary>
    [HttpGet("getMembers")]
    public ActionResult<IReadOnlyList<MemberDto>> GetMembers()
    {
        // Listeyi MemberService'ten alıp 200 OK ile arayüze döndürür.
        return Ok(members.GetMembers());
    }

    /// <summary>Tek üyeyi kimliğiyle getirir.</summary>
    [HttpGet("getMemberById/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<MemberDto> GetById(int id)
    {
        return Ok(members.GetById(id));
    }

    /// <summary>Yeni üye ekler. Boş veya 2 karakterden kısa ad 400 döner.</summary>
    [HttpPost("createMember")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<MemberDto> Create(MemberRequest request)
    {
        var member = members.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, member);
    }

    /// <summary>Üyenin adını günceller.</summary>
    [HttpPut("updateMember/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<MemberDto> Update(int id, MemberRequest request)
    {
        return Ok(members.Update(id, request));
    }

    /// <summary>(EKLENDİ) Üyeyi kimliğiyle siler. Aynı adlı diğer üyeler etkilenmez. Başarılıysa 204 döner.</summary>
    [HttpDelete("deleteMember/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Delete(int id)
    {
        members.DeleteMember(id);
        return NoContent();
    }

    /// <summary>Üyenin kayıtlı olduğu ders türlerini getirir.</summary>
    [HttpGet("getMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> GetLessons(int id)
    {
        return Ok(lessons.GetLessons(id));
    }

    /// <summary>Üyenin ders türü kayıtlarını verilen listeyle değiştirir.</summary>
    [HttpPut("updateMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> UpdateLessons(int id, MemberLessonsRequest request)
    {
        return Ok(lessons.UpdateLessons(id, request));
    }

    /// <summary>Üyenin aylık aidat tanımını getirir.</summary>
    [HttpGet("getMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> GetMonthlyFee(int id)
    {
        return Ok(fees.GetMonthlyFee(id));
    }

    /// <summary>Üyenin aylık aidat tanımını günceller (ödeme kaydı oluşturmaz).</summary>
    [HttpPut("updateMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        return Ok(fees.UpdateMonthlyFee(id, request));
    }

    /// <summary>Üyenin belirli dönem (yyyy-MM) aidatını getirir.</summary>
    [HttpGet("getMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> GetDue(int id, string period)
    {
        return Ok(fees.GetDue(id, period));
    }

    /// <summary>Üyenin dönem aidatını kaydeder veya günceller.</summary>
    [HttpPut("updateMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> UpdateDue(int id, string period, MembershipDueRequest request)
    {
        return Ok(fees.UpdateDue(id, period, request));
    }
}
