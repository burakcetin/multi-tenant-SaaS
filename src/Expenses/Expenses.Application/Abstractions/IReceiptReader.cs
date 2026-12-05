namespace Expenses.Application.Abstractions;

public interface IReceiptReader
{
    // Görseldeki metin; OCR servisine ulaşılamazsa null (fiş yine kaydedilir, alanlar elle girilir).
    Task<string?> ReadTextAsync(byte[] content, string contentType, CancellationToken ct = default);
}
