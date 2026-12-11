namespace StudioManagement.Models;

// Oturumların bağlandığı salonun kimliğini ve adını taşır.
public record Room(
    int Id,
    string Name);
