namespace StudioManagement.Models;

// Üyenin belirli bir aya ait ödeme tutarını ve ödeme durumunu temsil eder.
public record MembershipDue(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid);
