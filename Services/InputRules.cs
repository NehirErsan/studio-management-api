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

    // ---------------- (EKLENDİ) Denge Studio platform kuralları ----------------
    private static readonly System.Text.RegularExpressions.Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    private static readonly System.Text.RegularExpressions.Regex PhonePattern = new(@"^[0-9 +()-]{7,20}$");
    private static readonly System.Text.RegularExpressions.Regex UsernamePattern = new(@"^[a-z0-9._-]{3,40}$");

    // Boş e-posta "yok" demektir; doluysa biçimi doğrulanır.
    public static string? Email(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > 120 || !EmailPattern.IsMatch(trimmed)) throw new ValidationException("Geçerli bir e-posta adresi girin; örnek: ad@ornek.com.");
        return trimmed.ToLowerInvariant();
    }

    public static string? Phone(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (!PhonePattern.IsMatch(trimmed)) throw new ValidationException("Telefon yalnızca rakam, boşluk, +, -, ( ) içerebilir ve 7-20 karakter olmalıdır.");
        return trimmed;
    }

    public static string Username(string? value)
    {
        var trimmed = value?.Trim().ToLowerInvariant() ?? "";
        if (!UsernamePattern.IsMatch(trimmed))
            throw new ValidationException("Kullanıcı adı 3-40 karakter olmalı; yalnızca küçük harf, rakam, nokta, tire ve alt çizgi içerebilir.");
        return trimmed;
    }

    // Şifre kuralı: en az minLength karakter, en az bir harf ve bir rakam.
    public static string Password(string? value, int minLength, string field = "Şifre")
    {
        if (string.IsNullOrEmpty(value) || value.Length < minLength || value.Length > 128)
            throw new ValidationException($"{field} en az {minLength} karakter olmalıdır.");
        if (!value.Any(char.IsLetter) || !value.Any(char.IsDigit))
            throw new ValidationException($"{field} en az bir harf ve bir rakam içermelidir.");
        return value;
    }

    public static string Text(string? value, string field, int min, int max)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length < min || trimmed.Length > max) throw new ValidationException($"{field} {min}-{max} karakter olmalıdır.");
        return trimmed;
    }
}
