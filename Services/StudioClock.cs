namespace StudioManagement.Services;

// Sunucunun konumu değişse bile “bugün” hesabı İstanbul saatine göre yapılır.
public class StudioClock
{
    private readonly TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
}
