namespace StudioManagement.Models;

public record Session(
    int Id,
    DateOnly Date,
    TimeOnly Time,
    int LessonTypeId,
    int RoomId,
    int TrainerId
);