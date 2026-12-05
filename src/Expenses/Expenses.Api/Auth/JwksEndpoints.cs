using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Expenses.Api.Auth;

// Diğer servislerin token doğrulaması için: OIDC discovery + açık anahtarlar.
// Notification Service JwtBearer'da sadece Authority'yi verir; anahtarı buradan çekip cache'ler,
// tanımadığı bir kid görünce kendiliğinden yeniden çeker (anahtar değişimi kesintisiz).
public static class JwksEndpoints
{
    public static void MapJwks(this IEndpointRouteBuilder app)
    {
        app.MapGet("/.well-known/openid-configuration", (HttpRequest request, IOptions<JwtOptions> options) => Results.Ok(new
        {
            issuer = options.Value.Issuer,
            jwks_uri = $"{request.Scheme}://{request.Host}/.well-known/jwks.json",
            id_token_signing_alg_values_supported = new[] { SecurityAlgorithms.RsaSha256 }
        })).AllowAnonymous().ExcludeFromDescription();

        app.MapGet("/.well-known/jwks.json", (SigningKeyProvider keys) =>
        {
            var parameters = keys.PublicKey.Parameters;
            return Results.Ok(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA",
                        use = "sig",
                        alg = SecurityAlgorithms.RsaSha256,
                        kid = keys.PublicKey.KeyId,
                        n = Base64UrlEncoder.Encode(parameters.Modulus),
                        e = Base64UrlEncoder.Encode(parameters.Exponent)
                    }
                }
            });
        }).AllowAnonymous().ExcludeFromDescription();
    }
}
