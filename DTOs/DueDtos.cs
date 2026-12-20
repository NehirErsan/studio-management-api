using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// (EKLENDİ) Aidat takibi ekranının listeleme, ekleme ve durum değiştirme sözleşmeleri.
public record DueListItemDto(
    int MemberId,
    string MemberName,
    string Period,
    decimal Amount,
    bool IsPaid,
    DateTimeOffset? PaidAt,
    string Currency);

// {"memberId":1,"period":"2026-12","amount":1800,"isPaid":false}
public class CreateDueRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir üye seçin.")]
    public int MemberId { get; set; }

    [Required(ErrorMessage = "Dönem zorunludur (yyyy-MM).")]
    [RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$", ErrorMessage = "Dönem yyyy-MM biçiminde olmalıdır; örnek: 2026-12.")]
    public string Period { get; set; } = "";

    [Required(ErrorMessage = "Tutar zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Tutar 0'dan büyük ve en fazla 1000000 olmalıdır.")]
    public decimal? Amount { get; set; }

    public bool IsPaid { get; set; }
}

// {"isPaid":true}  → ödendi,  {"isPaid":false} → bekliyor
public class DueStatusRequest
{
    [Required(ErrorMessage = "Ödeme durumu (isPaid) zorunludur.")]
    public bool? IsPaid { get; set; }
}
