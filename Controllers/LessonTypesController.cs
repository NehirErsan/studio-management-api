using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

[ApiController]
[Route("api/lesson-types")]
public class LessonTypesController(CatalogService service) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<LookupDto>> GetLessonTypes()
    {
        return Ok(service.GetLessonTypes());
    }
}
