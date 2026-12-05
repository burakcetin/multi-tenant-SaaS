using Expenses.Application.Abstractions;
using Expenses.Application.Common;

namespace Expenses.Application.Auth;

// Email aynı kalır, hesap tenant'a aittir: aynı email farklı tenant'larda ayrı hesaplar olarak bulunabilir
// (case: kullanıcı tek tenant'a aittir, email tenant bazında tekildir).
// Login email + şifreyle yapılır; şifresi tutan tüm hesaplar kullanıcının tenant listesi olur.
public class AuthService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator tokenGenerator,
    ICurrentUser currentUser)
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var memberships = (await users.FindAllByEmailAsync(request.Email, ct))
            .Where(m => passwordHasher.Verify(m.User, request.Password))
            .ToList();

        // Varsayılan: alfabetik ilk tenant. Kullanıcı switch-tenant ile değiştirir.
        return memberships.Count == 0 ? null : Issue(memberships[0], memberships);
    }

    public async Task<LoginResponse> SwitchTenantAsync(SwitchTenantRequest request, CancellationToken ct = default)
    {
        var email = currentUser.Email ?? throw new ForbiddenException("Kullanıcı çözümlenemedi.");

        // Sadece login'de şifresi doğrulanmış tenant'lar arasında geçiş yapılabilir.
        var memberships = (await users.FindAllByEmailAsync(email, ct))
            .Where(m => currentUser.AvailableTenantIds.Contains(m.Tenant.Id))
            .ToList();

        var target = memberships.FirstOrDefault(m => m.Tenant.Code == request.TenantCode.Trim().ToLowerInvariant())
                     ?? throw new ForbiddenException("Bu şirkete geçiş yetkiniz yok.");

        return Issue(target, memberships);
    }

    private LoginResponse Issue(UserMembership active, IReadOnlyList<UserMembership> memberships)
    {
        var token = tokenGenerator.Generate(active.User, memberships.Select(m => m.User));

        return new LoginResponse(
            token.Token,
            token.ExpiresAt,
            ToInfo(active),
            memberships.Select(ToInfo).ToList());
    }

    private static TenantInfo ToInfo(UserMembership m) => new(m.Tenant.Id, m.Tenant.Code, m.Tenant.Name);
}
