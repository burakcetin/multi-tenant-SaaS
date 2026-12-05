using Expenses.Application.Abstractions;
using Expenses.Application.Auth;
using Expenses.Application.Common;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Moq;

namespace Expenses.UnitTests;

public class AuthServiceTests
{
    private const string Email = "personel2@test.com";
    private const string Password = "Passw0rd!";

    private readonly Tenant _acme = new("Acme A.Ş.", "acme");
    private readonly Tenant _globex = new("Globex Ltd.", "globex");
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IJwtTokenGenerator> _tokens = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    private readonly User _acmeAccount;
    private readonly User _globexAccount;

    public AuthServiceTests()
    {
        _acmeAccount = new User(_acme.Id, Email, "Personel İki", [Role.Personnel]);
        _globexAccount = new User(_globex.Id, Email, "Personel İki", [Role.HR]);

        _users.Setup(u => u.FindAllByEmailAsync(Email, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UserMembership(_acmeAccount, _acme), new UserMembership(_globexAccount, _globex)]);
        _tokens.Setup(t => t.Generate(It.IsAny<User>(), It.IsAny<IEnumerable<User>>()))
            .Returns(new AccessToken("token", DateTime.UtcNow.AddHours(1)));
    }

    private AuthService CreateService() => new(_users.Object, _hasher.Object, _tokens.Object, _currentUser.Object);

    [Fact]
    public async Task Login_WithTwoAccounts_ReturnsFirstTenantAndBothInList()
    {
        _hasher.Setup(h => h.Verify(It.IsAny<User>(), Password)).Returns(true);

        var response = await CreateService().LoginAsync(new LoginRequest(Email, Password));

        Assert.Equal("acme", response!.Tenant.Code);
        Assert.Equal(["acme", "globex"], response.Tenants.Select(t => t.Code));
    }

    [Fact]
    public async Task Login_OnlyAccountsWithMatchingPassword_AreAvailable()
    {
        _hasher.Setup(h => h.Verify(_acmeAccount, Password)).Returns(false);
        _hasher.Setup(h => h.Verify(_globexAccount, Password)).Returns(true);

        var response = await CreateService().LoginAsync(new LoginRequest(Email, Password));

        Assert.Equal("globex", response!.Tenant.Code);
        Assert.Single(response.Tenants);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsNull()
    {
        _hasher.Setup(h => h.Verify(It.IsAny<User>(), It.IsAny<string>())).Returns(false);

        Assert.Null(await CreateService().LoginAsync(new LoginRequest(Email, "yanlis")));
    }

    [Fact]
    public async Task SwitchTenant_ToVerifiedTenant_IssuesTokenForThatAccount()
    {
        _currentUser.SetupGet(u => u.Email).Returns(Email);
        _currentUser.SetupGet(u => u.AvailableTenantIds).Returns([_acme.Id, _globex.Id]);

        var response = await CreateService().SwitchTenantAsync(new SwitchTenantRequest("globex"));

        Assert.Equal("globex", response.Tenant.Code);
        _tokens.Verify(t => t.Generate(_globexAccount, It.IsAny<IEnumerable<User>>()), Times.Once);
    }

    [Fact]
    public async Task SwitchTenant_ToUnverifiedTenant_IsForbidden()
    {
        _currentUser.SetupGet(u => u.Email).Returns(Email);
        _currentUser.SetupGet(u => u.AvailableTenantIds).Returns([_acme.Id]);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService().SwitchTenantAsync(new SwitchTenantRequest("globex")));
    }
}
