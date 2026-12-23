// API başlarken depolamayı, servisleri, tarayıcı erişimini ve HTTP yollarını ayarlar.
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using StudioManagement.Controllers;
using StudioManagement.Repositories;
using StudioManagement.Services;
using Microsoft.AspNetCore.Authentication;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Production, Render ve container her zaman sınırlı sınıf demosudur.
var publicDemo = !builder.Environment.IsDevelopment()
    || builder.Configuration.GetValue<bool>("Demo:Public")
    || Environment.GetEnvironmentVariable("RENDER") == "true"
    || Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
// (DEĞİŞTİ) Storage:Provider = Auto (varsayılan): bilgisayarda kayıtlı bir Supabase bağlantısı
// (user-secrets → ConnectionStrings:StudioDatabase) varsa Postgres, yoksa Memory seçilir.
// Böylece API hangi yolla başlatılırsa başlatılsın (dotnet run, VS Code, betik) yanlışlıkla
// boş bellek veritabanıyla açılmaz. Memory veya Postgres açıkça yazılırsa o kullanılır.
var configuredProvider = builder.Configuration["Storage:Provider"];
var hasConnection = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("StudioDatabase"));
var provider = configuredProvider is null or "" or "Auto"
    ? (hasConnection && !publicDemo ? "Postgres" : "Memory")
    : configuredProvider;
if (provider is not ("Memory" or "Postgres"))
    throw new InvalidOperationException("Storage:Provider yalnızca Auto, Memory veya Postgres olabilir.");
if (publicDemo && provider != "Memory")
    throw new InvalidOperationException("Public demo yalnızca sentetik Memory verisiyle çalışır. Storage__Provider=Memory kullanın.");

var port = Environment.GetEnvironmentVariable("PORT");
if (port is not null)
{
    if (!int.TryParse(port, out var portNumber) || portNumber < 1024 || portNumber > 65535)
        throw new InvalidOperationException("PORT 1024-65535 arasında bir sayı olmalıdır.");
    builder.WebHost.UseUrls($"http://0.0.0.0:{portNumber}");
}

builder.Services.AddControllers(options => options.Filters.Add<ApiExceptionFilter>())
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
            new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState)
            {
                Status = 400,
                Title = "Giriş geçersiz. Alanları ve JSON biçimini kontrol edin."
            });
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // (EKLENDİ) Controller'lardaki /// <summary> açıklamaları Swagger'da her endpoint'in altında görünür.
    var xmlPath = Path.Combine(AppContext.BaseDirectory, "StudioManagement.xml");
    if (File.Exists(xmlPath)) options.IncludeXmlComments(xmlPath);
});

builder.Services.AddSingleton<StudioClock>();
// Memory geçicidir ve uygulama yeniden başlayınca sıfırlanır; Postgres veriyi kalıcı saklar.
if (provider == "Memory")
{
    builder.Services.AddSingleton<IStudioRepository>(services =>
        new MockStudioRepository(services.GetRequiredService<StudioClock>(), publicDemo));
    builder.Services.AddSingleton<IPlatformRepository>(services => new MemoryPlatformRepository(   // EKLENDİ
        services.GetRequiredService<IStudioRepository>(), services.GetRequiredService<StudioClock>()));
}
else
{
    // Bağlantı JSON dosyasından veya komut satırından alınmaz.
    var secretConfiguration = new ConfigurationBuilder();
    if (builder.Environment.IsDevelopment()) secretConfiguration.AddUserSecrets<Program>(optional: true);
    secretConfiguration.AddEnvironmentVariables();
    var connectionString = secretConfiguration.Build().GetConnectionString("StudioDatabase");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Postgres seçildi: ConnectionStrings__StudioDatabase ortam değişkenini veya ConnectionStrings:StudioDatabase user-secret değerini ayarlayın.");
    try
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString)
        {
            IncludeErrorDetail = false,
            LogParameters = false
        };
        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(settings.ConnectionString));
        builder.Services.AddSingleton<IStudioRepository, PostgresStudioRepository>();
        builder.Services.AddSingleton<IPlatformRepository, PostgresPlatformRepository>();   // EKLENDİ
    }
    catch (ArgumentException)
    {
        throw new InvalidOperationException("PostgreSQL bağlantı biçimi geçersiz. Backend bağlantı ayarını kontrol edin.");
    }
}
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddScoped<LessonTypeService>();
builder.Services.AddScoped<TrainerService>();
builder.Services.AddScoped<MemberService>();
builder.Services.AddScoped<MemberLessonService>();
builder.Services.AddScoped<MembershipFeeService>();
builder.Services.AddScoped<ReportService>();   // EKLENDİ: raporlar
// (EKLENDİ) Denge Studio platformu: giriş, üye paneli, rezervasyon, bildirim, hafıza haritası, radar, ayarlar
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<MemberProfileService>();
builder.Services.AddScoped<JourneyService>();
builder.Services.AddScoped<RadarService>();
builder.Services.AddScoped<OverviewService>();
builder.Services.AddScoped<MeService>();
builder.Services.AddHostedService<ReminderBackgroundService>();

// (EKLENDİ) Kimlik doğrulama: ASP.NET Core çerez oturumu. Çerez şifreli ve imzalıdır (Data Protection),
// JavaScript okuyamaz (HttpOnly), başka siteden gönderilemez (SameSite=Strict).
// API olduğu için giriş sayfasına yönlendirme yerine 401 / 403 döner.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "denge_auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
        // Her istekte: çerezdeki hesap hâlâ var mı? Silinen üye / yöneticinin oturumu anında geçersiz olur.
        options.Events.OnValidatePrincipal = async context =>
        {
            var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
            var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
            var valid = int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && auth.Resolve(role, id) is not null;
            if (!valid)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();
// (EKLENDİ) Giriş uçlarına kaba kuvvet koruması: IP başına dakikada 10 istek, aşılırsa 429.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("React", policy =>
    // DEĞİŞTİ: silme (DELETE) ve aidat durumu (PATCH) istekleri için izin eklendi.
    // (DEĞİŞTİ) AllowCredentials: tarayıcı oturum çerezini API'ye gönderebilsin. Yalnızca listedeki adresler (localhost:5173).
    policy.WithOrigins(origins).WithMethods("GET", "POST", "PUT", "PATCH", "DELETE").WithHeaders("Content-Type").AllowCredentials()));

var app = builder.Build();
// (EKLENDİ) Başlarken hangi veri kaynağının kullanıldığı terminalde açıkça yazılır.
app.Logger.LogWarning("[VERİ KAYNAĞI] {Provider}{Note}", provider,
    provider == "Postgres" ? " — Supabase PostgreSQL (kalıcı)" : " — bellek (API kapanınca veriler silinir)");
if (provider == "Postgres")
{
    try
    {
        // Eksik şema veya ulaşılamayan DB, ilk öğrenci isteğini beklemeden anlaşılır hata verir.
        var repository = (PostgresStudioRepository)app.Services.GetRequiredService<IStudioRepository>();
        repository.CheckConnection();
    }
    catch (Exception error) when (error is NpgsqlException or ArgumentException or TimeoutException)
    {
        throw new InvalidOperationException("PostgreSQL bağlantısı/şeması doğrulanamadı. Bağlantıyı, backend rolü yetkilerini ve database/01_schema.sql kurulumunu kontrol edin. Bellek moduna geçilmedi.");
    }
}
if (publicDemo)
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value?.TrimEnd('/');
        var allowedPath = string.Equals(path, "/api/dashboard/getDashboardSummary", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "/api/sessions/getTodaySessions", StringComparison.OrdinalIgnoreCase);
        var allowedMethod = HttpMethods.IsGet(context.Request.Method)
            || (HttpMethods.IsOptions(context.Request.Method)
                && context.Request.Headers.AccessControlRequestMethod == "GET");
        if (!allowedPath || !allowedMethod)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next(context);
    });
}
if (app.Environment.IsDevelopment() && !publicDemo)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors("React");
app.UseRateLimiter();        // EKLENDİ
app.UseAuthentication();     // EKLENDİ: çerezden kullanıcıyı okur
app.UseAuthorization();      // EKLENDİ: [Authorize(Roles = ...)] kurallarını uygular
app.MapControllers();
app.Run();
