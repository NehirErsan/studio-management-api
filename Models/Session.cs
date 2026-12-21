namespace StudioManagement.Models;

// Belirli bir tarih ve saatte hangi dersin, hangi salonda, hangi eğitmenle yapılacağını tutar.
// Capacity: oturuma en fazla kaç üyenin kaydedilebileceği (EKLENDİ).
public record Session(
    int Id,
    DateOnly Date,
    TimeOnly Time,
    int LessonTypeId,
    int RoomId,
    int TrainerId,
    int Capacity = 10
);
