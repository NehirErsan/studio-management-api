using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Yönetici ve üye girişi, ilk yönetici kurulumu, şifre sıfırlama ve şifre değiştirme.
// Çerez (oturum) oluşturma controller'da yapılır; burada yalnızca kimlik ve iş kuralları doğrulanır.
// Hatalı girişte "kullanıcı yok" ile "şifre yanlış" ayırt edilmez: saldırgan geçerli kullanıcı adlarını öğrenemez.
public class AuthService(
    IStudioRepository studio, IPlatformRepository platform, EmailSender email, StudioClock clock, ILogger<AuthService> logger)
{
    public const string AdminRole = "Admin";
    public const string MemberRole = "Member";
    private const int ResetMinutes = 15;
    private const int MaxResetAttempts = 5;

    public SetupStatusDto GetSetupStatus(string studioName) => new(platform.CountAdmins() == 0, studioName);

    // İlk yönetici hesabı yalnızca hiç yönetici yokken oluşturulabilir; sonrasında bu uç 409 döner.
    public AuthUserDto SetupAdmin(AdminSetupRequest request)
    {
        if (platform.CountAdmins() > 0) throw new ConflictException("Yönetici hesabı zaten oluşturulmuş. Giriş ekranını kullanın.");
        var username = InputRules.Username(request.Username);
        var fullName = InputRules.Name(request.FullName, "Ad soyad");
        var mail = InputRules.Email(request.Email);
        var password = InputRules.Password(request.Password, 8);
        var admin = platform.AddAdmin(username, fullName, mail, Passwords.Hash(password));
        return new AuthUserDto(AdminRole, admin.Id, admin.FullName);
    }

    public AuthUserDto LoginAdmin(AdminLoginRequest request)
    {
        var admin = string.IsNullOrWhiteSpace(request.Username) ? null : platform.FindAdmin(request.Username);
        // Kullanıcı yoksa da aynı süre harcanır (zamanlama farkından kullanıcı adı anlaşılmasın).
        if (!Passwords.Verify(request.Password ?? "", admin?.PasswordHash ?? DummyHash) || admin is null)
            throw new UnauthorizedAccessException("Kullanıcı adı veya şifre hatalı.");
        return new AuthUserDto(AdminRole, admin.Id, admin.FullName);
    }

    // Üye girişi: ad soyad + şifre. Aynı adlı birden çok üye olabilir; şifresi eşleşen tek üye girilir.
    public AuthUserDto LoginMember(MemberLoginRequest request)
    {
        var name = (request.Name ?? "").Trim();
        var candidates = studio.GetMembers().Where(m => InputRules.TurkishIgnoreCase.Equals(m.Name.Trim(), name)).ToArray();
        var matches = candidates.Where(m => Passwords.Verify(request.Password ?? "", platform.GetProfile(m.Id).PasswordHash)).ToArray();
        if (candidates.Length == 0) Passwords.Verify(request.Password ?? "", DummyHash);
        if (matches.Length != 1) throw new UnauthorizedAccessException("Ad soyad veya şifre hatalı. Şifrenizi bilmiyorsanız stüdyo ile iletişime geçin.");
        return new AuthUserDto(MemberRole, matches[0].Id, matches[0].Name);
    }

    // Çerezdeki kimlik her istekte doğrulanır: hesap silindiyse oturum anında geçersiz olur.
    public AuthUserDto? Resolve(string? role, int id) => role switch
    {
        AdminRole => platform.GetAdmin(id) is { } admin ? new AuthUserDto(AdminRole, admin.Id, admin.FullName) : null,
        MemberRole => studio.GetMember(id) is { } member ? new AuthUserDto(MemberRole, member.Id, member.Name) : null,
        _ => null
    };

    // Şifremi unuttum: 6 haneli kod üretilir, yalnızca özeti saklanır, 15 dakika geçerlidir.
    // Kod API konsoluna yazılır; SMTP ayarlıysa yöneticinin e-postasına da gönderilir.
    public MessageDto ForgotPassword(ForgotPasswordRequest request)
    {
        var admin = string.IsNullOrWhiteSpace(request.Username) ? null : platform.FindAdmin(request.Username);
        if (admin is not null)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            platform.SetAdminResetCode(admin.Id, Passwords.Hash(code), clock.UtcNow.AddMinutes(ResetMinutes), 0);
            logger.LogWarning("[ŞİFRE SIFIRLAMA] Kullanıcı: {User} · Kod: {Code} · {Minutes} dakika geçerli.", admin.Username, code, ResetMinutes);
            email.Send(admin.Email, "Şifre sıfırlama kodu", $"Şifre sıfırlama kodunuz: {code}\nKod {ResetMinutes} dakika geçerlidir. Bu isteği siz yapmadıysanız dikkate almayın.");
        }
        return new MessageDto("Hesap bulunduysa 6 haneli sıfırlama kodu oluşturuldu. Kod e-posta adresinize (ayarlıysa) ve sunucu konsoluna yazılır; 15 dakika geçerlidir.");
    }

    public MessageDto ResetPassword(ResetPasswordRequest request)
    {
        var admin = platform.FindAdmin(request.Username ?? "") ?? throw new ValidationException("Kod geçersiz veya süresi dolmuş.");
        var newPassword = InputRules.Password(request.NewPassword, 8, "Yeni şifre");
        if (admin.ResetCodeHash is null || admin.ResetExpiresAt is null || admin.ResetExpiresAt < clock.UtcNow)
            throw new ValidationException("Kod geçersiz veya süresi dolmuş. Yeni kod isteyin.");
        if (admin.ResetAttempts >= MaxResetAttempts)
            throw new ValidationException("Çok fazla hatalı deneme yapıldı. Yeni kod isteyin.");
        if (!Passwords.Verify((request.Code ?? "").Trim(), admin.ResetCodeHash))
        {
            platform.SetAdminResetCode(admin.Id, admin.ResetCodeHash, admin.ResetExpiresAt, admin.ResetAttempts + 1);
            throw new ValidationException($"Kod hatalı. Kalan deneme hakkı: {MaxResetAttempts - admin.ResetAttempts - 1}.");
        }
        platform.UpdateAdminPassword(admin.Id, Passwords.Hash(newPassword));
        return new MessageDto("Şifreniz güncellendi. Yeni şifrenizle giriş yapabilirsiniz.");
    }

    public MessageDto ChangeMemberPassword(int memberId, ChangePasswordRequest request)
    {
        if (!Passwords.Verify(request.CurrentPassword ?? "", platform.GetProfile(memberId).PasswordHash))
            throw new ValidationException("Mevcut şifre hatalı.");
        platform.SetMemberPassword(memberId, Passwords.Hash(InputRules.Password(request.NewPassword, 6, "Yeni şifre")));
        return new MessageDto("Şifreniz güncellendi.");
    }

    // Kullanıcı bulunamadığında da PBKDF2 çalışsın diye kullanılan sabit özet (hiçbir şifreyle eşleşmez).
    private static readonly string DummyHash = Passwords.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
}
