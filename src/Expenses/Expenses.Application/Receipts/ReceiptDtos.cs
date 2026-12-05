using Expenses.Domain.Entities;

namespace Expenses.Application.Receipts;

public record ReceiptResponse(
    Guid Id,
    string FileName,
    bool OcrSucceeded,
    DateOnly? ReceiptDate,
    decimal? TotalAmount,
    string? Serial,
    string? Number,
    string? TaxNo,
    Guid? DuplicateExpenseId)
{
    public static ReceiptResponse From(Receipt r, Guid? duplicateExpenseId) => new(
        r.Id, r.FileName, r.OcrText is not null, r.ReceiptDate, r.TotalAmount, r.Serial, r.Number, r.TaxNo, duplicateExpenseId);
}

public record ReceiptFile(byte[] Content, string ContentType, string FileName);
