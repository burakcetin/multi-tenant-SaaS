using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Expenses.Api.Auth;

// Token'ları imzalayan RSA anahtarı. Özel anahtar sadece bu serviste; diğer servisler açık anahtarı JWKS'ten alır.
public sealed class SigningKeyProvider
{
    private SigningKeyProvider(RSA rsa, bool isEphemeral)
    {
        PrivateKey = new RsaSecurityKey(rsa);
        PrivateKey.KeyId = Base64UrlEncoder.Encode(PrivateKey.ComputeJwkThumbprint());

        // JWKS'e sadece açık parametreler gider.
        PublicKey = new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false)) { KeyId = PrivateKey.KeyId };
        IsEphemeral = isEphemeral;
    }

    public RsaSecurityKey PrivateKey { get; }
    public RsaSecurityKey PublicKey { get; }
    public bool IsEphemeral { get; }

    public static SigningKeyProvider Create(string? privateKeyPath)
    {
        var rsa = RSA.Create(2048);

        if (string.IsNullOrWhiteSpace(privateKeyPath))
            return new SigningKeyProvider(rsa, isEphemeral: true);

        rsa.ImportFromPem(File.ReadAllText(privateKeyPath));
        return new SigningKeyProvider(rsa, isEphemeral: false);
    }
}
