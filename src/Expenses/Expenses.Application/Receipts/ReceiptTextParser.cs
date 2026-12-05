using System.Globalization;
using System.Text.RegularExpressions;
using Expenses.Domain.Entities;

namespace Expenses.Application.Receipts;

// OCR metninden fiş alanlarını çıkarır. OCR hatalı okuyabilir: bulunamayan alan null kalır,
// tutar formda önerilir ve kullanıcı düzeltebilir.
public static partial class ReceiptTextParser
{
    // Matbu fişte "Sıra" etiketi çoğu zaman okunamıyor; seri satırından sonraki birkaç satırda 6 haneli numara aranır.
    private const int SerialNumberSearchLines = 3;

    public static ReceiptFields Parse(string text)
    {
        var lines = Normalize(text)
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        var (serial, serialLine) = FindSerial(lines);
        var number = FindNumber(lines) ?? (serial is null ? null : FindPrintedNumber(lines, serialLine));

        return new ReceiptFields(FindDate(lines), FindTotal(lines), serial, number, FindTaxNo(lines));
    }

    // OCR "FİŞ", "FIŞ", "FIS" gibi farklı okuyabilir; harfler büyütülüp Türkçe karakterler sadeleştirilir.
    private static string Normalize(string text) => text
        .ToUpperInvariant()
        .Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G')
        .Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C')
        .Replace("\r", "");

    private static DateOnly? FindDate(string[] lines)
    {
        foreach (var match in lines.SelectMany(l => DateRegex().Matches(l)))
        {
            var value = $"{match.Groups["d"].Value}.{match.Groups["m"].Value}.{match.Groups["y"].Value}";
            if (DateOnly.TryParseExact(value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
        }

        return null;
    }

    // "GENEL TOPLAM" / "TOPLAM" satırlarının sonuncusu; "TOPKDV", "KDV TOPLAM" gibi satırlar hariç.
    private static decimal? FindTotal(string[] lines)
    {
        for (var i = lines.Length - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (!line.Contains("TOPLAM") || line.Contains("KDV"))
                continue;

            var amounts = AmountRegex().Matches(line);
            if (amounts.Count > 0)
            {
                var last = amounts[^1];
                var integer = last.Groups["int"].Value.Replace(".", "");
                return decimal.Parse($"{integer}.{last.Groups["dec"].Value}", CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    private static (string? Serial, int Line) FindSerial(string[] lines)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            var match = SerialRegex().Match(lines[i]);
            if (match.Success)
                return (match.Groups[1].Value, i);
        }

        return (null, -1);
    }

    private static string? FindNumber(string[] lines) =>
        lines.Select(l => NumberRegex().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value;

    private static string? FindPrintedNumber(string[] lines, int serialLine) =>
        lines.Skip(serialLine).Take(SerialNumberSearchLines + 1)
            .Select(l => PrintedNumberRegex().Match(l))
            .FirstOrDefault(m => m.Success)?.Value;

    // VKN (10 hane) / TCKN (11 hane): "VKN:" etiketiyle ya da vergi dairesi satırında veya bir üst satırda.
    private static string? FindTaxNo(string[] lines)
    {
        var labeled = lines.Select(l => TaxNoLabelRegex().Match(l)).FirstOrDefault(m => m.Success);
        if (labeled is not null)
            return labeled.Groups[1].Value;

        for (var i = 0; i < lines.Length; i++)
        {
            if (!TaxOfficeRegex().IsMatch(lines[i]))
                continue;

            foreach (var line in new[] { lines[i], i > 0 ? lines[i - 1] : "" })
            {
                var match = TaxNoRegex().Match(line);
                if (match.Success)
                    return match.Value;
            }
        }

        return null;
    }

    [GeneratedRegex(@"\b(?<d>\d{2})[./-](?<m>\d{2})[./-](?<y>\d{4})\b")]
    private static partial Regex DateRegex();

    // 1.234,56 · 427,43 · 90.20
    [GeneratedRegex(@"(?<int>\d{1,3}(?:\.\d{3})+|\d+)[,.](?<dec>\d{2})(?!\d)")]
    private static partial Regex AmountRegex();

    [GeneratedRegex(@"SERI\s*[:*«.]\s*([A-Z]{1,3})\b")]
    private static partial Regex SerialRegex();

    [GeneratedRegex(@"(?:SIRA|FIS\s*NO)\s*[:.]?\s*(\d{3,8})\b")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex PrintedNumberRegex();

    [GeneratedRegex(@"VKN\s*[:.]?\s*(\d{10,11})\b")]
    private static partial Regex TaxNoLabelRegex();

    [GeneratedRegex(@"\bV\.\s?D\b|\bVD\b|VERGI DAIRESI")]
    private static partial Regex TaxOfficeRegex();

    [GeneratedRegex(@"\b\d{10,11}\b")]
    private static partial Regex TaxNoRegex();
}
