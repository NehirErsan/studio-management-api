using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(DashboardService service) : ControllerBase
{
    [HttpGet("summary")]
    public ActionResult<DashboardSummaryDto> GetSummary()
    {
        return Ok(service.GetSummary());
    }
}
