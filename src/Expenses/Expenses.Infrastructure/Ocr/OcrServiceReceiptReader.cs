using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Expenses.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Expenses.Infrastructure.Ocr;

// OCR servisi (src/Ocr, Python + Tesseract) görseli metne çevirir.
// OCR opsiyonel bir kolaylık: servis yoksa veya hata verirse fiş yine kaydedilir, kullanıcı alanları elle girer.
public class OcrServiceReceiptReader(HttpClient http, ILogger<OcrServiceReceiptReader> logger) : IReceiptReader
{
    private record OcrResult(string Text);

    public async Task<string?> ReadTextAsync(byte[] content, string contentType, CancellationToken ct = default)
    {
        try
        {
            using var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            using var form = new MultipartFormDataContent { { file, "file", "receipt" } };

            using var response = await http.PostAsync("ocr", form, ct);
            response.EnsureSuccessStatusCode();

            return (await response.Content.ReadFromJsonAsync<OcrResult>(ct))?.Text;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Fiş OCR servisinden okunamadı.");
            return null;
        }
    }
}
