namespace StudioManagement.Models;

// Üyenin kimliğini, adını ve varsayılan aylık aidat tutarını taşır.
public record Member(
    int Id,
    string Name,
    decimal MonthlyFee);
