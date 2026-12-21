using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Aidat takibi: tüm aidatları listeleme, ekleme, ödendi/bekliyor durumu ve hatalı kaydı silme.
// İş kuralları mevcut MembershipFeeService'e yeni metot olarak eklendi; ayrı servis açılmadı.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/dues")]
public class DuesController(MembershipFeeService fees) : ControllerBase
{
    /// <summary>Aidatları listeler. period=yyyy-MM, status=paid|pending|all, memberId isteğe bağlı.</summary>
    [HttpGet("getDues")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<DueListItemDto>> GetDues([FromQuery] string? period, [FromQuery] string? status, [FromQuery] int? memberId)
        => Ok(fees.GetDues(period, status, memberId));

    /// <summary>Yeni aidat kaydı ekler. Aynı üye + dönem için kayıt varsa 409 döner.</summary>
    [HttpPost("createDue")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<DueListItemDto> Create(CreateDueRequest request)
    {
        var due = fees.CreateDue(request);
        return Created($"/api/members/getMemberDue/{due.MemberId}/{due.Period}", due);
    }

    /// <summary>Aidatın ödendi / bekliyor durumunu değiştirir. Ödendi yapılınca ödeme tarihi kaydedilir.</summary>
    [HttpPatch("updateDueStatus/{memberId:int}/{period}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<DueListItemDto> UpdateStatus(int memberId, string period, DueStatusRequest request)
        => Ok(fees.UpdateDueStatus(memberId, period, request));

    /// <summary>Hatalı aidat kaydını siler.</summary>
    [HttpDelete("deleteDue/{memberId:int}/{period}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Delete(int memberId, string period)
    {
        fees.DeleteDue(memberId, period);
        return NoContent();
    }
}
