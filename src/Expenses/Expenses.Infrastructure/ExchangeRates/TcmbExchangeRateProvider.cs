using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Domain.Enums;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Expenses.Infrastructure.ExchangeRates;

// TCMB günlük kur bülteni (today.xml). Bülten iş günlerinde bir kez yayınlanır; hafta sonu son bülten döner.
// Retry/timeout: AddStandardResilienceHandler (DependencyInjection.cs).
public class TcmbExchangeRateProvider(HttpClient http, IMemoryCache cache, ILogger<TcmbExchangeRateProvider> logger)
    : IExchangeRateProvider
{
    private const string CacheKey = "tcmb-today";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    public record Bulletin(DateOnly Date, IReadOnlyDictionary<string, decimal> Rates);

    public async Task<ExchangeRate> GetTryRateAsync(Currency currency, CancellationToken ct = default)
    {
        if (currency == Currency.TRY)
            return new ExchangeRate(1m, DateOnly.FromDateTime(DateTime.UtcNow));

        var bulletin = await cache.GetOrCreateAsync(CacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return FetchAsync(ct);
        });

        return bulletin!.Rates.TryGetValue(currency.ToString(), out var rate)
            ? new ExchangeRate(rate, bulletin.Date)
            : throw new ExternalServiceException($"TCMB bülteninde {currency} kuru bulunamadı.");
    }

    private async Task<Bulletin> FetchAsync(CancellationToken ct)
    {
        try
        {
            await using var stream = await http.GetStreamAsync("today.xml", ct);
            return Parse(await XDocument.LoadAsync(stream, LoadOptions.None, ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or XmlException or FormatException)
        {
            // Hata cache'lenmez; bir sonraki istek tekrar dener.
            logger.LogError(ex, "TCMB kurları alınamadı.");
            throw new ExternalServiceException("Kur bilgisi şu an alınamıyor, lütfen daha sonra tekrar deneyin.");
        }
    }

    // Döviz alış kuru (ForexBuying) kullanılır: yabancı para değerlemesinde esas alınan kur.
    // Unit: JPY gibi bazı dövizler 100 birim üzerinden yayınlanır.
    public static Bulletin Parse(XDocument xml)
    {
        var root = xml.Root ?? throw new FormatException("Boş TCMB bülteni.");
        var date = DateOnly.ParseExact((string?)root.Attribute("Date") ?? "", "MM/dd/yyyy", CultureInfo.InvariantCulture);

        var rates = root.Elements("Currency")
            .Select(e => new
            {
                Code = (string?)e.Attribute("CurrencyCode"),
                Unit = (string?)e.Element("Unit"),
                Buying = (string?)e.Element("ForexBuying")
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.Code) && !string.IsNullOrWhiteSpace(x.Buying))
            .ToDictionary(
                x => x.Code!,
                x => decimal.Parse(x.Buying!, CultureInfo.InvariantCulture) / int.Parse(x.Unit ?? "1", CultureInfo.InvariantCulture));

        return new Bulletin(date, rates);
    }
}
