using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Stüdyo ayarları: iletişim bilgileri ve kuralların eşikleri (son ödeme günü, hatırlatma, radar, iptal süresi).
public class SettingsService(IPlatformRepository platform)
{
    public SettingsDto Get()
    {
        var values = platform.GetSettings();
        string Text(string key, string fallback = "") => values.TryGetValue(key, out var v) ? v : fallback;
        int Number(string key, int fallback) => int.TryParse(values.GetValueOrDefault(key), out var n) ? n : fallback;
        return new SettingsDto(Text("studioName", "Denge Studio"), Text("phone"), Text("email"), Text("address"),
            Number("dueDay", 10), Number("reminderDays", 7), Number("inactiveDays", 14), Number("cancelThreshold", 3),
            Number("cancelWindowHours", 2));
    }

    public SettingsDto Update(SettingsRequest request)
    {
        static void Range(int value, int min, int max, string field)
        {
            if (value < min || value > max) throw new System.ComponentModel.DataAnnotations.ValidationException($"{field} {min}-{max} arasında olmalıdır.");
        }
        var name = InputRules.Text(request.StudioName, "Stüdyo adı", 2, 80);
        var phone = InputRules.Phone(request.Phone) ?? "";
        var email = InputRules.Email(request.Email) ?? "";
        var address = (request.Address ?? "").Trim();
        if (address.Length > 200) throw new System.ComponentModel.DataAnnotations.ValidationException("Adres en fazla 200 karakter olabilir.");
        Range(request.DueDay, 1, 28, "Son ödeme günü");
        Range(request.ReminderDays, 1, 60, "Hatırlatma süresi (gün)");
        Range(request.InactiveDays, 3, 180, "Devamsızlık eşiği (gün)");
        Range(request.CancelThreshold, 1, 30, "İptal eşiği");
        Range(request.CancelWindowHours, 0, 72, "İptal süresi (saat)");
        platform.SaveSettings(new Dictionary<string, string>
        {
            ["studioName"] = name, ["phone"] = phone, ["email"] = email, ["address"] = address,
            ["dueDay"] = request.DueDay.ToString(), ["reminderDays"] = request.ReminderDays.ToString(),
            ["inactiveDays"] = request.InactiveDays.ToString(), ["cancelThreshold"] = request.CancelThreshold.ToString(),
            ["cancelWindowHours"] = request.CancelWindowHours.ToString()
        });
        return Get();
    }
}
