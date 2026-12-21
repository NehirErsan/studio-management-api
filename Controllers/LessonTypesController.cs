using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Ders türlerinin listelenmesi, eklenmesi, güncellenmesi ve güvenli silinmesi.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/lesson-types")]
public class LessonTypesController(LessonTypeService service) : ControllerBase
{
    /// <summary>Tüm ders türlerini listeler.</summary>
    [HttpGet("getLessonTypes")]
    public ActionResult<IReadOnlyList<LookupDto>> GetLessonTypes()
    {
        return Ok(service.GetLessonTypes());
    }

    /// <summary>(EKLENDİ) Tek ders türünü getirir.</summary>
    [HttpGet("getLessonTypeById/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LookupDto> GetById(int id) => Ok(service.GetById(id));

    /// <summary>(EKLENDİ) Yeni ders türü ekler.</summary>
    [HttpPost("createLessonType")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<LookupDto> Create(NameRequest request)
    {
        var lesson = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = lesson.Id }, lesson);
    }

    /// <summary>(EKLENDİ) Ders türü adını günceller.</summary>
    [HttpPut("updateLessonType/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<LookupDto> Update(int id, NameRequest request) => Ok(service.Update(id, request));

    /// <summary>(EKLENDİ) Ders türünü siler. Oturumda veya üye kaydında kullanılıyorsa 409 döner.</summary>
    [HttpDelete("deleteLessonType/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult Delete(int id)
    {
        service.DeleteLessonType(id);
        return NoContent();
    }
}
