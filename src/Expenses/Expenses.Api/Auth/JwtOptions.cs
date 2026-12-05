namespace Expenses.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = null!;

    // Bu API'nin kabul ettiği audience.
    public string Audience { get; init; } = null!;

    // Üretilen token'ın geçerli olduğu servisler; her servis sadece kendi adını kabul eder.
    public string[] IssuedAudiences { get; init; } = [];

    public int ExpiresMinutes { get; init; } = 60;

    // RSA özel anahtarı (PEM). Boşsa açılışta geçici anahtar üretilir (sadece geliştirme).
    public string? PrivateKeyPath { get; init; }
}
