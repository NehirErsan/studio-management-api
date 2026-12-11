using System.ComponentModel.DataAnnotations;

namespace StudioManagement.Services;

// Farklı servislerin aynı para doğrulama kurallarını kullanmasını sağlar.
public static class InputRules
{
    public static decimal Money(decimal? value, string field)
    {
        // Geçersiz tutar yuvarlanıp kaydedilmez; iki basamağı aşarsa istek reddedilir.
        if (value is null || value < 0 || value > 1000000 || decimal.Round(value.Value, 2) != value)
            throw new ValidationException($"{field} 0-1000000 arasında, en fazla iki ondalık basamaklı olmalıdır.");
        return value.Value;
    }
}
