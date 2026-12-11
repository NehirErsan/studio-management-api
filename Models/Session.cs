namespace StudioManagement.Models;

// Belirli bir tarih ve saatte hangi dersin, hangi salonda, hangi eğitmenle yapılacağını tutar.
public record Session(
    int Id,
    DateOnly Date,
    TimeOnly Time,
    int LessonTypeId,
    int RoomId,
    int TrainerId
);