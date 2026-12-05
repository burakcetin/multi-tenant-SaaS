using Contracts.Correlation;
using Contracts.Internal;

namespace Notifications.Api.Clients;

public record ExpenseDetails(Guid Id, Guid EmployeeId, string Category, decimal Amount, string Currency, string Description, string Status);

// Retry, timeout ve circuit breaker AddStandardResilienceHandler ile eklenir (Program.cs).
public class ExpenseApiClient(HttpClient http, ILogger<ExpenseApiClient> logger)
{
    // Detay bildirimi zenginleştirmek içindir; alınamazsa null döner ve bildirim detaysız gönderilir.
    public async Task<ExpenseDetails?> GetAsync(Guid tenantId, Guid expenseId, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/expenses/{expenseId}");
            request.Headers.Add(InternalApi.TenantIdHeader, tenantId.ToString());
            if (CorrelationContext.Current is { } correlationId)
                request.Headers.Add(CorrelationContext.HeaderName, correlationId);

            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<ExpenseDetails>(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Harcama detayı alınamadı: {ExpenseId}", expenseId);
            return null;
        }
    }
}
