using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

[ApiController]
[Route("api/members")]
public class MembersController(MemberService service) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<MemberDto>> GetMembers()
    {
        return Ok(service.GetMembers());
    }

    [HttpGet("{id:int}")]
    public ActionResult<MemberDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost]
    public ActionResult<MemberDto> Create(MemberRequest request)
    {
        var member = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, member);
    }

    [HttpPut("{id:int}")]
    public ActionResult<MemberDto> Update(int id, MemberRequest request)
    {
        return Ok(service.Update(id, request));
    }

    [HttpGet("{id:int}/lessons")]
    public ActionResult<MemberLessonsDto> GetLessons(int id)
    {
        return Ok(service.GetLessons(id));
    }

    [HttpPut("{id:int}/lessons")]
    public ActionResult<MemberLessonsDto> UpdateLessons(int id, MemberLessonsRequest request)
    {
        return Ok(service.UpdateLessons(id, request));
    }

    [HttpGet("{id:int}/monthly-fee")]
    public ActionResult<MonthlyFeeDto> GetMonthlyFee(int id)
    {
        return Ok(service.GetMonthlyFee(id));
    }

    [HttpPut("{id:int}/monthly-fee")]
    public ActionResult<MonthlyFeeDto> UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        return Ok(service.UpdateMonthlyFee(id, request));
    }

    [HttpGet("{id:int}/dues/{period}")]
    public ActionResult<MembershipDueDto> GetDue(int id, string period)
    {
        return Ok(service.GetDue(id, period));
    }

    [HttpPut("{id:int}/dues/{period}")]
    public ActionResult<MembershipDueDto> UpdateDue(int id, string period, MembershipDueRequest request)
    {
        return Ok(service.UpdateDue(id, period, request));
    }
}
