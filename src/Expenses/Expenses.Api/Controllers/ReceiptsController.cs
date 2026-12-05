using Expenses.Api.Auth;
using Expenses.Application.Receipts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("api/receipts")]
[Authorize(Roles = RoleNames.Personnel)]
public class ReceiptsController(ReceiptService receiptService) : ControllerBase
{
    // Fiş görseli (JPG/PNG, en fazla 5 MB) yüklenir; OCR ile okunan alanlar ve mükerrer uyarısı döner.
    // Talep oluştururken/güncellerken dönen Id, ReceiptId olarak gönderilir.
    [HttpPost]
    [RequestSizeLimit(ReceiptService.MaxSizeBytes + 64 * 1024)]
    public async Task<ReceiptResponse> Upload(IFormFile file, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await receiptService.UploadAsync(file.FileName, stream.ToArray(), ct);
    }
}
