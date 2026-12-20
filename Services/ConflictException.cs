namespace StudioManagement.Services;

// (EKLENDİ) İstek biçim olarak doğru ama iş kuralı nedeniyle uygulanamıyorsa fırlatılır.
// Örnek: salona bağlı oturum varken salonu silmek. ApiExceptionFilter bunu 409 Conflict'e çevirir.
public class ConflictException(string message) : Exception(message);
