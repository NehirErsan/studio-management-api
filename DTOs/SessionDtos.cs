using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Oturum ekleme veya güncelleme isteğini ve programa gönderilen yanıtları tanımlar.
public record TodaySessionDto(
    int Id,
    string Time,
    string Lesson,
    string Room,
    string Trainer);

public record SessionDto(
    int Id,
    DateOnly Date,
    string Time,
    int LessonTypeId,
    string Lesson,
    int RoomId,
    string Room,
    int TrainerId,
    string Trainer);

public class SessionRequest
{
    [Required(ErrorMessage = "Tarih zorunludur (yyyy-MM-dd).")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Saat zorunludur (HH.mm).")]
    [RegularExpression(@"^([01]\d|2[0-3])\.[0-5]\d$", ErrorMessage = "Saat HH.mm biçiminde olmalıdır; örnek: 17.00.")]
    public string Time { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir ders türü kimliği girin.")]
    public int LessonTypeId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir salon kimliği girin.")]
    public int RoomId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir eğitmen kimliği girin.")]
    public int TrainerId { get; set; }
}
