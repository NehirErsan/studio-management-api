using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// (EKLENDİ) Giriş / çıkış. Başarılı girişte sunucu, imzalı ve şifreli bir oturum çerezi (denge_auth) yazar:
// HttpOnly (JavaScript okuyamaz), SameSite=Strict (başka siteden gönderilemez). Rol bilgisi çerezin içindedir
// ve her istekte sunucu tarafında doğrulanır; tarayıcıdaki adres değiştirilerek yetki kazanılamaz.
// Şifre denenen uçlar (giriş, kurulum, şifre sıfırlama) dakikada 10 istekle sınırlıdır (kaba kuvvet denemelerine karşı, 429).
// Oturum kontrolü (me), kurulum durumu ve çıkış bu sınırın dışındadır; yoksa birkaç sayfa yenilemesi girişi kilitler.
[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public class AuthController(AuthService auth, SettingsService settings) : ControllerBase
{
    /// <summary>İlk yönetici hesabı oluşturulmuş mu? (needsSetup=true ise kurulum ekranı gösterilir.)</summary>
    [HttpGet("getSetupStatus")]
    [DisableRateLimiting] // her sayfa açılışında çağrılır; şifre denemesi değildir
    [AllowAnonymous]
    public ActionResult<SetupStatusDto> GetSetupStatus() => Ok(auth.GetSetupStatus(settings.Get().StudioName));

    /// <summary>İlk yönetici hesabını oluşturur ve giriş yapar. Yönetici varsa 409.</summary>
    [HttpPost("setupAdmin")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthUserDto>> SetupAdmin(AdminSetupRequest request)
    {
        var user = auth.SetupAdmin(request);
        await SignIn(user, TimeSpan.FromHours(12));
        return Ok(user);
    }

    /// <summary>Yönetici girişi (kullanıcı adı veya e-posta + şifre). Hatalıysa 401.</summary>
    [HttpPost("adminLogin")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthUserDto>> AdminLogin(AdminLoginRequest request)
    {
        var user = auth.LoginAdmin(request);
        await SignIn(user, TimeSpan.FromHours(12));
        return Ok(user);
    }

    /// <summary>Üye girişi (ad soyad + şifre). Oturum 30 gün hatırlanır. Hatalıysa 401.</summary>
    [HttpPost("memberLogin")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthUserDto>> MemberLogin(MemberLoginRequest request)
    {
        var user = auth.LoginMember(request);
        await SignIn(user, TimeSpan.FromDays(30));
        return Ok(user);
    }

    /// <summary>Oturumu kapatır (çerez silinir).</summary>
    [HttpPost("logout")]
    [DisableRateLimiting] // şifre denemesi değildir
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>Açık oturumun sahibi. Oturum yoksa 401; arayüz bu yanıtla kullanıcıyı doğru panele yönlendirir.</summary>
    [HttpGet("me")]
    [DisableRateLimiting] // her sayfa açılışında çağrılır; şifre denemesi değildir
    [Authorize]
    public ActionResult<AuthUserDto> Me() => Ok(new AuthUserDto(
        User.FindFirstValue(ClaimTypes.Role)!, int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), User.Identity!.Name!));

    /// <summary>Yönetici "şifremi unuttum": 15 dakika geçerli 6 haneli kod üretir (hesap var/yok bilgisi verilmez).</summary>
    [HttpPost("forgotPassword")]
    [AllowAnonymous]
    public ActionResult<MessageDto> ForgotPassword(ForgotPasswordRequest request) => Ok(auth.ForgotPassword(request));

    /// <summary>Kod ile yeni şifre belirler. En fazla 5 hatalı deneme.</summary>
    [HttpPost("resetPassword")]
    [AllowAnonymous]
    public ActionResult<MessageDto> ResetPassword(ResetPasswordRequest request) => Ok(auth.ResetPassword(request));

    private Task SignIn(AuthUserDto user, TimeSpan lifetime)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.Add(lifetime) });
    }
}
