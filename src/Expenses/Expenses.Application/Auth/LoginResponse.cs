namespace Expenses.Application.Auth;

public record TenantInfo(Guid Id, string Code, string Name);

// Tenants: kullanıcının geçiş yapabileceği tüm tenant'lar (en az biri, aktif olan dahil).
public record LoginResponse(string AccessToken, DateTime ExpiresAt, TenantInfo Tenant, IReadOnlyList<TenantInfo> Tenants);
