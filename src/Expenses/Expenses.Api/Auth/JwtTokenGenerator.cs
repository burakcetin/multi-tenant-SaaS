using System.Security.Claims;
using Expenses.Application.Abstractions;
using Expenses.Application.Auth;
using Expenses.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Expenses.Api.Auth;

public class JwtTokenGenerator(IOptions<JwtOptions> options, SigningKeyProvider keys) : IJwtTokenGenerator
{
    public AccessToken Generate(User user, IEnumerable<User> accounts)
    {
        var jwt = options.Value;
        var expiresAt = DateTime.UtcNow.AddMinutes(jwt.ExpiresMinutes);

        var claims = new List<Claim>
        {
            new(AppClaims.UserId, user.Id.ToString()),
            new(AppClaims.TenantId, user.TenantId.ToString()),
            new(AppClaims.Email, user.Email)
        };
        claims.AddRange(user.Roles.Select(role => new Claim(AppClaims.Role, role.ToString())));
        claims.AddRange(accounts.Select(a => new Claim(AppClaims.Membership, $"{a.TenantId}:{a.Id}:{string.Join(',', a.Roles)}")));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = jwt.Issuer,
            // Birden fazla audience: "aud" JSON dizisi olarak yazılır.
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Aud] = jwt.IssuedAudiences },
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(keys.PrivateKey, SecurityAlgorithms.RsaSha256)
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}
