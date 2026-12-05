namespace Expenses.Application.Auth;

public record LoginRequest(string Email, string Password);

public record SwitchTenantRequest(string TenantCode);
