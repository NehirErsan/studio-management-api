namespace StudioManagement.Models;

// Eğitmenin kimliğini, adını ve saatlik ücretini taşır.
public record Trainer(int Id, string Name, decimal HourlyFee);
