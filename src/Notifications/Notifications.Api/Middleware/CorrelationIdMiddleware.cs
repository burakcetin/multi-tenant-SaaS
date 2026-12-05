using Contracts.Correlation;

namespace Notifications.Api.Middleware;

public class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationContext.HeaderName].ToString();
        var correlationId = string.IsNullOrWhiteSpace(incoming) || incoming.Length > CorrelationContext.MaxLength
            ? Guid.NewGuid().ToString("N")
            : incoming;

        CorrelationContext.Current = correlationId;
        context.Response.Headers[CorrelationContext.HeaderName] = correlationId;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
