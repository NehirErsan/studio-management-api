using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Üye, ders kaydı ve aidat işlemlerinde kullanılan JSON alanlarını tanımlar.
public record MemberDto(int Id, string Name);

public record MemberLessonsDto(
    int MemberId,
    IReadOnlyList<LookupDto> Lessons);

public record MonthlyFeeDto(
    int MemberId,
    decimal MonthlyFee,
    string Currency);

// PaidAt alanı EKLENDİ: ödemenin alındığı an (ödenmediyse null).
public record MembershipDueDto(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid,
    bool IsRecorded,
    string Currency,
    DateTimeOffset? PaidAt = null);

public class MemberRequest
{
    [Required(ErrorMessage = "Üye adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Üye adı 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
}

// Boş dizi tüm ders seçimlerini kaldırır; alanı hiç göndermemek geçersizdir.
public class MemberLessonsRequest
{
    [Required(ErrorMessage = "Ders kimlikleri zorunludur; kaydı kaldırmak için boş dizi gönderin.")]
    public int[]? LessonTypeIds { get; set; }
}

public class MonthlyFeeRequest
{
    [Required(ErrorMessage = "Aylık aidat zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Aidat 0 ile 1000000 arasında olmalıdır.")]
    public decimal? MonthlyFee { get; set; }
}

public class MembershipDueRequest
{
    [Required(ErrorMessage = "Dönem tutarı zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Tutar 0 ile 1000000 arasında olmalıdır.")]
    public decimal? Amount { get; set; }
    [Required(ErrorMessage = "Ödeme durumu (isPaid) zorunludur.")]
    public bool? IsPaid { get; set; }
}
