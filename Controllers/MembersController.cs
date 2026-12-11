using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Üye, ders kaydı ve aidat isteklerini ilgili servislere yönlendirir.
[ApiController]
[Route("api/members")]
public class MembersController(
    MemberService members,
    MemberLessonService lessons,
    MembershipFeeService fees) : ControllerBase
{
    [HttpGet("getMembers")]
    public ActionResult<IReadOnlyList<MemberDto>> GetMembers()
    {
        // Listeyi MemberService'ten alıp 200 OK ile arayüze döndürür.
        return Ok(members.GetMembers());
    }

    [HttpGet("getMemberById/{id:int}")]
    public ActionResult<MemberDto> GetById(int id)
    {
        return Ok(members.GetById(id));
    }

    [HttpPost("createMember")]
    public ActionResult<MemberDto> Create(MemberRequest request)
    {
        var member = members.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, member);
    }

    [HttpPut("updateMember/{id:int}")]
    public ActionResult<MemberDto> Update(int id, MemberRequest request)
    {
        return Ok(members.Update(id, request));
    }

    [HttpGet("getMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> GetLessons(int id)
    {
        return Ok(lessons.GetLessons(id));
    }

    [HttpPut("updateMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> UpdateLessons(int id, MemberLessonsRequest request)
    {
        return Ok(lessons.UpdateLessons(id, request));
    }

    [HttpGet("getMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> GetMonthlyFee(int id)
    {
        return Ok(fees.GetMonthlyFee(id));
    }

    [HttpPut("updateMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        return Ok(fees.UpdateMonthlyFee(id, request));
    }

    [HttpGet("getMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> GetDue(int id, string period)
    {
        return Ok(fees.GetDue(id, period));
    }

    [HttpPut("updateMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> UpdateDue(int id, string period, MembershipDueRequest request)
    {
        return Ok(fees.UpdateDue(id, period, request));
    }
}
