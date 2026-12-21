using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Seçim listeleri, salon / eğitmen / ders türü CRUD işlemleri ve eğitmen ücreti için JSON sözleşmeleri.
public record LookupDto(int Id, string Name);
public record TrainerDto(int Id, string Name, decimal HourlyFee);
public record TrainerFeeDto(int TrainerId, decimal HourlyFee, string Currency);
public record MoveSessionsResultDto(int FromRoomId, int TargetRoomId, int MovedSessions);

public class TrainerFeeRequest
{
    [Required(ErrorMessage = "Saatlik ücret zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Ücret 0 ile 1000000 arasında olmalıdır.")]
    public decimal? HourlyFee { get; set; }
}

// (EKLENDİ) Salon ve ders türü ekleme / güncelleme gövdesi: {"name":"Salon 4"}
public class NameRequest
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
}

// (EKLENDİ) Eğitmen ekleme / güncelleme gövdesi: {"name":"Elif","hourlyFee":600}
public class TrainerRequest
{
    [Required(ErrorMessage = "Eğitmen adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Eğitmen adı 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Saatlik ücret zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Ücret 0 ile 1000000 arasında olmalıdır.")]
    public decimal? HourlyFee { get; set; }
}

// (EKLENDİ) Bir salondaki tüm oturumları başka salona taşıma gövdesi: {"targetRoomId":2}
public class MoveSessionsRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir hedef salon seçin.")]
    public int TargetRoomId { get; set; }
}
