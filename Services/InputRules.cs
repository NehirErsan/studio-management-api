using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace StudioManagement.Services;

// Farklı servislerin aynı doğrulama kurallarını kullanmasını sağlar.
// DTO üzerindeki [Required]/[StringLength] ilk savunma hattıdır; burada servis aynı kuralı
// tekrar uygular. Böylece Swagger, React veya başka bir istemci kuralı atlayamaz.
public static class InputRules
{
    public static readonly StringComparer TurkishIgnoreCase = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);

    public static decimal Money(decimal? value, string field)
    {
        // Geçersiz tutar yuvarlanıp kaydedilmez; iki basamağı aşarsa istek reddedilir.
        if (value is null || value < 0 || value > 1000000 || decimal.Round(value.Value, 2) != value)
            throw new ValidationException($"{field} 0-1000000 arasında, en fazla iki ondalık basamaklı olmalıdır.");
        return value.Value;
    }

    // (EKLENDİ) Boş / yalnızca boşluk / çok kısa adları engeller; baştaki ve sondaki boşlukları kırpar.
    public static string Name(string? value, string field)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length == 0) throw new ValidationException($"{field} boş olamaz.");
        if (trimmed.Length < 2 || trimmed.Length > 100)
            throw new ValidationException($"{field} 2-100 karakter olmalıdır.");
        return trimmed;
    }

    // (EKLENDİ) Aidat dönemi yyyy-MM biçiminde olmalı.
    public static string Period(string? period)
    {
        if (period is null || period.Length != 7 || !DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ValidationException("Dönem yyyy-MM biçiminde olmalıdır; örnek: 2026-12.");
        return period;
    }
}
