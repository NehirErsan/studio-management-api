using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Eğitmen listesi, eğitmen CRUD ve saatlik ücret isteklerini karşılar.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/trainers")]
public class TrainersController(TrainerService service) : ControllerBase
{
    /// <summary>Tüm eğitmenleri saatlik ücretleriyle listeler.</summary>
    [HttpGet("getTrainers")]
    public ActionResult<IReadOnlyList<TrainerDto>> GetTrainers()
    {
        return Ok(service.GetTrainers());
    }

    /// <summary>(EKLENDİ) Tek eğitmeni getirir.</summary>
    [HttpGet("getTrainerById/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<TrainerDto> GetById(int id) => Ok(service.GetById(id));

    /// <summary>(EKLENDİ) Yeni eğitmen ekler.</summary>
    [HttpPost("createTrainer")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<TrainerDto> Create(TrainerRequest request)
    {
        var trainer = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = trainer.Id }, trainer);
    }

    /// <summary>(EKLENDİ) Eğitmenin adını ve saatlik ücretini günceller.</summary>
    [HttpPut("updateTrainer/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<TrainerDto> Update(int id, TrainerRequest request) => Ok(service.Update(id, request));

    /// <summary>(EKLENDİ) Eğitmeni siler. Programda oturumu varsa 409 döner.</summary>
    [HttpDelete("deleteTrainer/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult Delete(int id)
    {
        service.DeleteTrainer(id);
        return NoContent();
    }

    /// <summary>Eğitmenin saatlik ücretini getirir.</summary>
    [HttpGet("getTrainerFee/{id:int}")]
    public ActionResult<TrainerFeeDto> GetFee(int id)
    {
        return Ok(service.GetTrainerFee(id));
    }

    /// <summary>Eğitmenin saatlik ücretini günceller.</summary>
    [HttpPut("updateTrainerFee/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<TrainerFeeDto> UpdateFee(int id, TrainerFeeRequest request)
    {
        return Ok(service.UpdateTrainerFee(id, request));
    }
}
