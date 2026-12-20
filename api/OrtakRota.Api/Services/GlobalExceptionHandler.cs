using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace OrtakRota.Api.Services;

// Yakalanmamış her hata burada tek tip, Türkçe bir ProblemDetails yanıtına çevrilir.
// İstemci (mobil uygulama, Swagger) yığın izi (stack trace) yerine anlaşılır bir mesaj ve traceId görür;
// ayrıntı sunucu günlüğüne yazılır.
internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, detail) = Describe(exception, context);

        if (status >= 500)
            _logger.LogError(exception, "İşlenmeyen hata: {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            _logger.LogWarning(exception, "İstek hatası ({Status}): {Method} {Path}", status, context.Request.Method, context.Request.Path);

        if (status == 499)
            return true;

        context.Response.StatusCode = status;
        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail
            }
        });
    }

    // Hata türüne göre durum kodu, başlık ve açıklama
    private static (int Status, string Title, string? Detail) Describe(Exception exception, HttpContext context) =>
        exception switch
        {
            // İstemci isteği iptal ettiyse (ör. uygulama kapandı) yanıt yazmaya gerek yok
            OperationCanceledException when context.RequestAborted.IsCancellationRequested
                => (499, "İstek iptal edildi.", null),
            DbUpdateConcurrencyException
                => (StatusCodes.Status409Conflict, "Kayıt bu sırada başka biri tarafından değiştirildi.",
                    "Sayfayı yenileyip tekrar deneyin."),
            DbUpdateException
                => (StatusCodes.Status409Conflict, "Kayıt veritabanına yazılamadı.",
                    "Kayıt başka verilerle ilişkili olabilir ya da aynı kayıt zaten var."),
            BadHttpRequestException bad
                => (bad.StatusCode, "İstek okunamadı.", "Gönderilen veri biçimini kontrol edin."),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.",
                  "Lütfen daha sonra tekrar deneyin. Sorun sürerse traceId değerini paylaşın.")
        };
}
