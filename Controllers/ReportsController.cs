using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Tahsilat raporu. Toplamlar ReportService → repository üzerinden veritabanında hesaplanır.
[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService service) : ControllerBase
{
    /// <summary>Haftalık / aylık tahsilat, bekleyen aidatlar, 6 aylık eğilim ve eğitmen ders yükü. date verilmezse bugün.</summary>
    [HttpGet("getFinanceReport")]
    public ActionResult<FinanceReportDto> GetFinanceReport([FromQuery] DateOnly? date) => Ok(service.GetFinanceReport(date));
}
