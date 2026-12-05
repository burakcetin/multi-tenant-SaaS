using System.Net;
using System.Xml.Linq;
using Expenses.Application.Common;
using Expenses.Domain.Enums;
using Expenses.Infrastructure.ExchangeRates;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Expenses.UnitTests;

public class TcmbExchangeRateProviderTests
{
    // TCMB today.xml'den kısaltılmış örnek (04.12.2026 bülteni).
    private const string SampleXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <Tarih_Date Tarih="04.12.2026" Date="12/04/2026" Bulten_No="2026/229">
          <Currency CrossOrder="0" Kod="USD" CurrencyCode="USD">
            <Unit>1</Unit><ForexBuying>50.8084</ForexBuying><ForexSelling>50.8999</ForexSelling>
          </Currency>
          <Currency CrossOrder="9" Kod="EUR" CurrencyCode="EUR">
            <Unit>1</Unit><ForexBuying>54.8849</ForexBuying><ForexSelling>54.9838</ForexSelling>
          </Currency>
          <Currency CrossOrder="5" Kod="JPY" CurrencyCode="JPY">
            <Unit>100</Unit><ForexBuying>31.4794</ForexBuying><ForexSelling>31.6879</ForexSelling>
          </Currency>
          <Currency CrossOrder="0" Kod="XDR" CurrencyCode="XDR">
            <Unit>1</Unit><ForexBuying>67.8836</ForexBuying><ForexSelling/>
          </Currency>
        </Tarih_Date>
        """;

    [Fact]
    public void Parse_ReadsForexBuyingAndBulletinDate()
    {
        var bulletin = TcmbExchangeRateProvider.Parse(XDocument.Parse(SampleXml));

        Assert.Equal(new DateOnly(2026, 12, 4), bulletin.Date);
        Assert.Equal(50.8084m, bulletin.Rates["USD"]);
        Assert.Equal(54.8849m, bulletin.Rates["EUR"]);
        Assert.Equal(0.314794m, bulletin.Rates["JPY"]);
    }

    [Fact]
    public async Task GetTryRate_FetchesOnce_ThenUsesCache()
    {
        var handler = new StubHandler(HttpStatusCode.OK, SampleXml);
        var provider = CreateProvider(handler);

        var usd = await provider.GetTryRateAsync(Currency.USD);
        var eur = await provider.GetTryRateAsync(Currency.EUR);

        Assert.Equal(50.8084m, usd.Rate);
        Assert.Equal(54.8849m, eur.Rate);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task GetTryRate_ForTry_DoesNotCallTcmb()
    {
        var handler = new StubHandler(HttpStatusCode.OK, SampleXml);

        var rate = await CreateProvider(handler).GetTryRateAsync(Currency.TRY);

        Assert.Equal(1m, rate.Rate);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task GetTryRate_WhenTcmbFails_ThrowsExternalServiceException()
    {
        var provider = CreateProvider(new StubHandler(HttpStatusCode.ServiceUnavailable, ""));

        await Assert.ThrowsAsync<ExternalServiceException>(() => provider.GetTryRateAsync(Currency.USD));
    }

    private static TcmbExchangeRateProvider CreateProvider(HttpMessageHandler handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/kurlar/") },
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<TcmbExchangeRateProvider>.Instance);

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
