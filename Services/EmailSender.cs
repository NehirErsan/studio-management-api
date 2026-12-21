using System.Net;
using System.Net.Mail;

namespace StudioManagement.Services;

// (EKLENDİ) Bildirimleri e-postayla da gönderir. SMTP bilgileri yalnızca user-secrets / ortam değişkeninden okunur:
//   Smtp:Host, Smtp:Port (587), Smtp:User, Smtp:Password, Smtp:From
// Ayar yoksa e-posta atlanır, bildirim yine uygulama içinde görünür (durum: "smtp-yok").
public class EmailSender(IConfiguration configuration, ILogger<EmailSender> logger)
{
    private string? Host => configuration["Smtp:Host"];
    private string? From => configuration["Smtp:From"] ?? configuration["Smtp:User"];
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(From);
    public string? FromAddress => IsConfigured ? From : null;

    // Dönen değer notifications.email_status sütununa yazılır.
    public string Send(string? to, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(to)) return "adres-yok";
        if (!IsConfigured) return "smtp-yok";
        try
        {
            using var client = new SmtpClient(Host, configuration.GetValue("Smtp:Port", 587))
            {
                EnableSsl = configuration.GetValue("Smtp:EnableSsl", true),
                Credentials = new NetworkCredential(configuration["Smtp:User"], configuration["Smtp:Password"]),
                Timeout = 10000
            };
            using var message = new MailMessage(From!, to, subject, body);
            client.Send(message);
            return "gonderildi";
        }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or FormatException)
        {
            // Şifre veya adres günlüğe yazılmaz; yalnızca hata türü.
            logger.LogWarning("E-posta gönderilemedi: {Type}", error.GetType().Name);
            return "hata";
        }
    }
}
