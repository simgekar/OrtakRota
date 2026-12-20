using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrtakRota.Api.Data;
using OrtakRota.Api.OpenApi;
using OrtakRota.Api.Services;
using OrtakRota.Web.Data;
using OrtakRota.Web.Models;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "'DefaultConnection' bağlantı dizesi bulunamadı. README.md dosyasındaki User Secrets adımını uygulayın.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// Kullanıcı ve rol yönetimi
builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

// JWT ayarları: Issuer/Audience appsettings.json'da, gizli anahtar (Jwt:Key) User Secrets'ta
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.Key) || Encoding.UTF8.GetByteCount(jwtOptions.Key) < 32)
{
    throw new InvalidOperationException(
        "'Jwt:Key' bulunamadı ya da 32 karakterden kısa. README.md dosyasındaki JWT anahtarı adımını uygulayın.");
}
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<TripAccessService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = TokenService.RoleClaimType
        };

        // Yönetici bir hesabı askıya alırsa o kullanıcının elindeki token da hemen geçersiz olur
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
                var user = userId is null ? null : await userManager.FindByIdAsync(userId);
                if (user is null || await userManager.IsLockedOutAsync(user))
                    context.Fail("Hesap bulunamadı ya da askıya alındı.");
            }
        };
    });
builder.Services.AddAuthorization();

// Türkçe karakterler (ş, ı, ğ...) JSON'da \u015f gibi kaçış dizisine çevrilmeden yazılsın
var turkishFriendlyEncoder = JavaScriptEncoder.Create(UnicodeRanges.All);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        o.JsonSerializerOptions.Encoder = turkishFriendlyEncoder;
    });

// Swagger (OpenAPI) dokümanında da enum'lar sayı yerine isimleriyle görünsün (ör. "Museum", "Editor")
// Hata yanıtları (ProblemDetails) da aynı ayarlarla yazılır
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.Encoder = turkishFriendlyEncoder;
});

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<DocumentInfoTransformer>();
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// Hata yönetimi: tüm hatalar tek tip, Türkçe ProblemDetails (application/problem+json) olarak döner
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        // Hata yakalayıcının kendi başlığını yazdığı durumlar dışında, durum koduna göre Türkçe başlık
        if (context.Exception is null && context.ProblemDetails.Status is int status
            && TurkishTitles.TryGetValue(status, out var title))
        {
            context.ProblemDetails.Title = title;
            context.ProblemDetails.Detail ??= TurkishDetails.GetValueOrDefault(status);
        }
        context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
    };
});

// Flutter uygulaması tarayıcıda (web) çalıştırıldığında API'ye erişebilsin
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "OrtakRota API v1");
        options.DocumentTitle = "OrtakRota API";
    });
}

await DbSeeder.SeedAsync(app.Services);

// Yakalanmayan hataları GlobalExceptionHandler'a gönderir;
// gövdesi boş 401/403/404/405 yanıtlarını da ProblemDetails'e çevirir
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Durum koduna göre Türkçe hata başlıkları ve açıklamaları
internal partial class Program
{
    private static readonly Dictionary<int, string> TurkishTitles = new()
    {
        [StatusCodes.Status400BadRequest] = "Gönderilen bilgilerde hata var.",
        [StatusCodes.Status401Unauthorized] = "Oturum açmanız gerekiyor.",
        [StatusCodes.Status403Forbidden] = "Bu işlem için yetkiniz yok.",
        [StatusCodes.Status404NotFound] = "Aranan kayıt ya da adres bulunamadı.",
        [StatusCodes.Status405MethodNotAllowed] = "Bu adres bu HTTP yöntemini desteklemiyor.",
        [StatusCodes.Status409Conflict] = "İstek mevcut verilerle çakışıyor.",
        [StatusCodes.Status415UnsupportedMediaType] = "İstek gövdesi JSON olmalıdır.",
        [StatusCodes.Status500InternalServerError] = "Beklenmeyen bir hata oluştu."
    };

    private static readonly Dictionary<int, string> TurkishDetails = new()
    {
        [StatusCodes.Status400BadRequest] = "Ayrıntılar 'errors' alanında alan alan listelenmiştir.",
        [StatusCodes.Status401Unauthorized] = "Token eksik, süresi dolmuş ya da hesap askıya alınmış. POST /api/Auth/login ile yeniden giriş yapın.",
        [StatusCodes.Status403Forbidden] = "Bu işlem için gezideki rolünüz ya da site rolünüz yeterli değil.",
        [StatusCodes.Status405MethodNotAllowed] = "Swagger'da bu adres için hangi yöntemlerin tanımlı olduğuna bakın."
    };
}
