using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Oturum ekleme veya güncelleme isteğini ve programa gönderilen yanıtları tanımlar.
public record TodaySessionDto(
    int Id,
    string Time,
    string Lesson,
    string Room,
    string Trainer);

// Capacity ve BookedCount alanları EKLENDİ: tabloda "3 / 10" doluluk bilgisi gösterilir.
public record SessionDto(
    int Id,
    DateOnly Date,
    string Time,
    int LessonTypeId,
    string Lesson,
    int RoomId,
    string Room,
    int TrainerId,
    string Trainer,
    int Capacity,
    int BookedCount);

// (EKLENDİ) Oturuma kayıtlı üyeler. Attended (EKLENDİ): katıldı / gelmedi / işaretlenmedi (null).
public record SessionMembersDto(
    int SessionId,
    int Capacity,
    int BookedCount,
    IReadOnlyList<SessionMemberItemDto> Members);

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

    // (EKLENDİ) Gönderilmezse 10 kabul edilir.
    [Range(1, 100, ErrorMessage = "Kapasite 1 ile 100 arasında olmalıdır.")]
    public int Capacity { get; set; } = 10;
}

// (EKLENDİ) Oturuma üye ekleme gövdesi: {"memberId":3}
public class SessionMemberRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir üye seçin.")]
    public int MemberId { get; set; }
}
