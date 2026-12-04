namespace StudioManagement.Models;

public record MembershipDue(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid);
