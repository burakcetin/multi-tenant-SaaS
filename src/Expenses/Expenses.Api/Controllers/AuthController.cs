using Expenses.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var response = await authService.LoginAsync(request, ct);
        return response is null ? Unauthorized() : Ok(response);
    }

    // Aynı email'in başka bir tenant'taki hesabına geçer; yeni token döner.
    [HttpPost("switch-tenant")]
    public Task<LoginResponse> SwitchTenant(SwitchTenantRequest request, CancellationToken ct)
        => authService.SwitchTenantAsync(request, ct);
}
