using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Npgsql;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Servislerden gelen hataları tek yerde uygun HTTP durumuna çevirir; controller'larda try/catch tekrarı olmaz.
//   ValidationException  → 400 Bad Request  (geçersiz giriş)
//   KeyNotFoundException → 404 Not Found    (kayıt yok)
//   ConflictException    → 409 Conflict     (iş kuralı: ör. bağlı oturumu olan salon)  ← EKLENDİ
//   UnauthorizedAccess   → 401              (hatalı kullanıcı adı / şifre)             ← EKLENDİ
//   FK / unique ihlali   → 409 Conflict     (veritabanı son savunma hattı)            ← EKLENDİ
//   Diğer Npgsql hataları→ 503              (veritabanına ulaşılamadı)
public class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (status, detail) = context.Exception switch
        {
            ValidationException e => (StatusCodes.Status400BadRequest, e.Message),
            KeyNotFoundException e => (StatusCodes.Status404NotFound, e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, e.Message),
            UnauthorizedAccessException e => (StatusCodes.Status401Unauthorized, e.Message),   // EKLENDİ: hatalı giriş
            PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
                (StatusCodes.Status409Conflict, "Kayıt başka kayıtlar tarafından kullanıldığı için işlem yapılamadı."),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
                (StatusCodes.Status409Conflict, "Aynı kayıt zaten mevcut."),
            NpgsqlException => (StatusCodes.Status503ServiceUnavailable, "Backend veritabanı bağlantısını ve şemasını kontrol edin."),
            _ => (0, "")
        };
        // Tanınmayan hataları burada değiştirmeyiz; ASP.NET Core kendi hata akışını işletir.
        if (status == 0) return;
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = status switch
            {
                400 => "Giriş geçersiz.",
                401 => "Giriş yapılamadı.",
                404 => "Kayıt bulunamadı.",
                409 => "İşlem iş kuralı nedeniyle yapılamadı.",
                _ => "Veritabanı işlemi tamamlanamadı."
            },
            Detail = detail
        }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
