using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Domain.Entities;

namespace Expenses.Application.Receipts;

public class ReceiptService(IReceiptRepository receipts, IReceiptReader reader, IUnitOfWork unitOfWork, ICurrentUser currentUser)
{
    public const int MaxSizeBytes = 5 * 1024 * 1024;
    private const int MaxFileNameLength = 200;

    // Fiş kaydedilir, OCR ile okunan alanlar ve mükerrer uyarısı döner. Talep oluşturulurken ReceiptId gönderilir.
    public async Task<ReceiptResponse> UploadAsync(string fileName, byte[] content, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Kullanıcı çözümlenemedi.");

        if (content.Length == 0 || content.Length > MaxSizeBytes)
            throw new BusinessRuleException("Fiş görseli boş olamaz ve en fazla 5 MB olabilir.");

        // İstemcinin bildirdiği Content-Type'a değil, dosyanın ilk byte'larına bakılır.
        var contentType = DetectImageType(content) ?? throw new BusinessRuleException("Sadece JPG veya PNG yüklenebilir.");

        var text = await reader.ReadTextAsync(content, contentType, ct);
        var fields = text is null ? ReceiptFields.Empty : ReceiptTextParser.Parse(text);

        var receipt = new Receipt(userId, CleanFileName(fileName), contentType, content, text, fields);
        receipts.Add(receipt);
        await unitOfWork.SaveChangesAsync(ct);

        var duplicateOf = receipt.DuplicateKey is { } key
            ? await receipts.FindExpenseByDuplicateKeyAsync(key, Guid.Empty, ct)
            : null;

        return ReceiptResponse.From(receipt, duplicateOf);
    }

    public static string? DetectImageType(byte[] content) => content switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        _ => null
    };

    private static string CleanFileName(string fileName)
    {
        // Tarayıcı "C:\fakepath\fis.jpg" gönderebilir; sunucu Linux'ta olsa da iki ayırıcı da temizlenir.
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..].Trim();
        if (string.IsNullOrWhiteSpace(name))
            name = "fis";
        return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;
    }
}
