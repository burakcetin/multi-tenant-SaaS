using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Contracts.Internal;
using Expenses.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Expenses.Api.Auth;

public class InternalApiKeyOptions : AuthenticationSchemeOptions
{
    public string ApiKey { get; set; } = "";
}

// Servisler arası çağrılar için: geçerli API key + X-Tenant-Id header'ı, sadece tenant_id claim'i olan bir principal üretir.
// Böylece tenant filter'ı servis çağrılarında da aynen çalışır.
public class InternalApiKeyHandler(IOptionsMonitor<InternalApiKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<InternalApiKeyOptions>(options, logger, encoder)
{
    public const string SchemeName = "InternalApiKey";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(InternalApi.ApiKeyHeader, out var apiKey))
            return Task.FromResult(AuthenticateResult.NoResult());

        if (string.IsNullOrEmpty(Options.ApiKey) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(apiKey.ToString()), Encoding.UTF8.GetBytes(Options.ApiKey)))
            return Task.FromResult(AuthenticateResult.Fail("Geçersiz API key."));

        if (!Guid.TryParse(Request.Headers[InternalApi.TenantIdHeader], out var tenantId))
            return Task.FromResult(AuthenticateResult.Fail($"{InternalApi.TenantIdHeader} header'ı eksik veya geçersiz."));

        var identity = new ClaimsIdentity([new Claim(AppClaims.TenantId, tenantId.ToString())], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
