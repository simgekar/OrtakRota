using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrtakRota.Api.OpenApi;

// Swagger sayfasının başlığı ve API'nin genel açıklaması
internal sealed class DocumentInfoTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "OrtakRota API",
            Version = "v1",
            Description =
                "Arkadaşlarla ortak seyahat planlayıcısı OrtakRota'nın mobil uygulama için REST API'si.\n\n" +
                "**Kullanım:** Önce `POST /api/Auth/login` ile giriş yapın, yanıttaki `token` değerini " +
                "sağ üstteki **Authorize** düğmesine yapıştırın.\n\n" +
                "**Gezi içi roller:** Kurucu her şeyi yapar, Düzenleyici içerik ekler ve düzenler, " +
                "İzleyici yalnızca görür. Admin tüm gezilerde Kurucu yetkisine sahiptir.\n\n" +
                "**Hatalar:** Tüm hatalar `application/problem+json` biçiminde, Türkçe `title` ve " +
                "`detail` alanlarıyla döner; doğrulama hataları `errors` alanında alan alan listelenir. " +
                "Beklenmeyen hatalarda `traceId` sunucu günlüğündeki kaydı bulmaya yarar.\n\n" +
                "**Demo hesaplar:** demo@ortakrota.com / Demo123 · admin@ortakrota.com / Admin123"
        };
        return Task.CompletedTask;
    }
}
