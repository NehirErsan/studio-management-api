using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Salonların listelenmesi, eklenmesi, güncellenmesi ve güvenli silinmesi.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/rooms")]
public class RoomsController(RoomService service) : ControllerBase
{
    /// <summary>Tüm salonları listeler.</summary>
    [HttpGet("getRooms")]
    public ActionResult<IReadOnlyList<LookupDto>> GetRooms()
    {
        return Ok(service.GetRooms());
    }

    /// <summary>(EKLENDİ) Tek salonu getirir.</summary>
    [HttpGet("getRoomById/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LookupDto> GetById(int id) => Ok(service.GetById(id));

    /// <summary>(EKLENDİ) Yeni salon ekler. Aynı adlı salon varsa 409 döner.</summary>
    [HttpPost("createRoom")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<LookupDto> Create(NameRequest request)
    {
        var room = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = room.Id }, room);
    }

    /// <summary>(EKLENDİ) Salon adını günceller.</summary>
    [HttpPut("updateRoom/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<LookupDto> Update(int id, NameRequest request) => Ok(service.Update(id, request));

    /// <summary>(EKLENDİ) Salonu siler. Salona bağlı oturum varsa silmez, 409 ve açıklama döner.</summary>
    [HttpDelete("deleteRoom/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult Delete(int id)
    {
        service.DeleteRoom(id);
        return NoContent();
    }

    /// <summary>(EKLENDİ) Salondaki tüm oturumları hedef salona taşır; ardından salon silinebilir.</summary>
    [HttpPut("moveRoomSessions/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<MoveSessionsResultDto> MoveSessions(int id, MoveSessionsRequest request) => Ok(service.MoveSessions(id, request));
}
