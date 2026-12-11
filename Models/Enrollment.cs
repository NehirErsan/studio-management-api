namespace StudioManagement.Models;

// Üyeyi bir ders türüne bağlar; belirli bir oturuma katılımı temsil etmez.
public record Enrollment(
    int MemberId,
    int LessonTypeId);
