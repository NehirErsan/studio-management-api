namespace StudioManagement.Models;

// (EKLENDİ) Bir üyenin belirli bir oturuma (tarih + saat) kaydıdır.
// Enrollment ders TÜRÜNE kayıttır; SessionBooking ise tek bir OTURUMA katılımdır.
public record SessionBooking(
    int SessionId,
    int MemberId,
    DateTimeOffset BookedAt);
