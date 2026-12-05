using Expenses.Domain.Enums;

namespace Expenses.Application.Abstractions;

// 1 birim dövizin TRY karşılığı ve kurun ait olduğu bülten tarihi.
public record ExchangeRate(decimal Rate, DateOnly Date);

public interface IExchangeRateProvider
{
    Task<ExchangeRate> GetTryRateAsync(Currency currency, CancellationToken ct = default);
}
