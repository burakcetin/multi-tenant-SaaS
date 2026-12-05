namespace Contracts.Internal;

// Servisler arası HTTP çağrılarında kullanılan header'lar.
public static class InternalApi
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string TenantIdHeader = "X-Tenant-Id";
}
