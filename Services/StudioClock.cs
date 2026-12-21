namespace StudioManagement.Services;

// Sunucunun konumu değişse bile “bugün” hesabı İstanbul saatine göre yapılır.
// (EKLENDİ) Rapor aralıkları için yerel gün başlangıcını UTC'ye çevirme ve hafta başı hesabı.
public class StudioClock
{
    private readonly TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    // İstanbul'daki bir günün 00.00'ını UTC zaman damgasına çevirir (ör. 2026-12-01 → 2026-11-30T21:00Z).
    public DateTimeOffset StartOfDayUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, timeZone), TimeSpan.Zero);
    }

    public DateTime ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTimeFromUtc(instant.UtcDateTime, timeZone);

    // Haftanın pazartesi günü (Türkiye'de hafta pazartesi başlar).
    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
