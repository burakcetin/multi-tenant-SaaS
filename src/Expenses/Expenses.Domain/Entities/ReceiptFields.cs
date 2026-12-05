using System.Globalization;

namespace Expenses.Domain.Entities;

// Fişten okunan alanlar; okunamayan alan null kalır.
public record ReceiptFields(DateOnly? Date, decimal? Total, string? Serial, string? Number, string? TaxNo)
{
    public static readonly ReceiptFields Empty = new(null, null, null, null, null);

    // Aynı fişin ikinci kez kullanılmasını yakalayan anahtar:
    // matbu fişte Seri + Sıra, yazar kasa fişinde VKN + tarih + fiş no.
    public string? DuplicateKey =>
        Serial is not null && Number is not null ? $"SN:{Serial}-{Number}"
        : TaxNo is not null && Date is { } date && Number is not null
            ? $"TX:{TaxNo}:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:{Number}"
        : null;
}
