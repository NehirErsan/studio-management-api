using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Eğitmen seçim listesi ve saatlik ücret isteklerini karşılar.
[ApiController]
[Route("api/trainers")]
public class TrainersController(TrainerService service) : ControllerBase
{
    [HttpGet("getTrainers")]
    public ActionResult<IReadOnlyList<LookupDto>> GetTrainers()
    {
        return Ok(service.GetTrainers());
    }

    [HttpGet("getTrainerFee/{id:int}")]
    public ActionResult<TrainerFeeDto> GetFee(int id)
    {
        return Ok(service.GetTrainerFee(id));
    }

    [HttpPut("updateTrainerFee/{id:int}")]
    public ActionResult<TrainerFeeDto> UpdateFee(int id, TrainerFeeRequest request)
    {
        return Ok(service.UpdateTrainerFee(id, request));
    }
}
