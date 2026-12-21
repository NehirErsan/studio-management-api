namespace StudioManagement.Models;

// Üyenin belirli bir aya ait ödeme tutarını ve ödeme durumunu temsil eder.
// PaidAt (EKLENDİ): ödemenin alındığı an. Haftalık/aylık tahsilat raporu bu alana göre hesaplanır;
// ödenmemiş kayıtta her zaman null'dır.
public record MembershipDue(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid,
    DateTimeOffset? PaidAt = null,
    string? PaymentMethod = null);   // EKLENDİ: nakit / kart / havale
