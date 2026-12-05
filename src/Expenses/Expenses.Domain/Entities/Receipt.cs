using Expenses.Domain.Common;

namespace Expenses.Domain.Entities;

// Fiş görseli ve OCR ile okunan alanlar. Yükleyen personel taslak talebine bağlar.
public class Receipt : TenantEntity
{
    private Receipt() { }

    public Receipt(Guid uploadedBy, string fileName, string contentType, byte[] content, string? ocrText, ReceiptFields fields)
    {
        UploadedBy = uploadedBy;
        FileName = fileName;
        ContentType = contentType;
        Content = content;
        OcrText = ocrText;
        ReceiptDate = fields.Date;
        TotalAmount = fields.Total;
        Serial = fields.Serial;
        Number = fields.Number;
        TaxNo = fields.TaxNo;
        DuplicateKey = fields.DuplicateKey;
    }

    public Guid UploadedBy { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public byte[] Content { get; private set; } = null!;

    // OCR servisi yanıt vermediyse null.
    public string? OcrText { get; private set; }

    public DateOnly? ReceiptDate { get; private set; }
    public decimal? TotalAmount { get; private set; }
    public string? Serial { get; private set; }
    public string? Number { get; private set; }
    public string? TaxNo { get; private set; }
    public string? DuplicateKey { get; private set; }
}
