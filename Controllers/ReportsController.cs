using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Tahsilat raporu. Toplamlar ReportService → repository üzerinden veritabanında hesaplanır.
// (EKLENDİ) Yalnızca yönetici: oturum yoksa 401, üye çağırırsa 403 (yetki sunucuda kontrol edilir).
[ApiController]
[Authorize(Roles = AuthService.AdminRole)]
[Route("api/reports")]
public class ReportsController(ReportService service) : ControllerBase
{
    /// <summary>Haftalık / aylık tahsilat, bekleyen aidatlar, 6 aylık eğilim ve eğitmen ders yükü. date verilmezse bugün.</summary>
    [HttpGet("getFinanceReport")]
    public ActionResult<FinanceReportDto> GetFinanceReport([FromQuery] DateOnly? date) => Ok(service.GetFinanceReport(date));
}
