using Contracts.Events;
using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Users;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Moq;

namespace Expenses.UnitTests;

public class UserServiceTests
{
    private readonly Tenant _acme = new("Acme A.Ş.", "acme");
    private readonly Tenant _globex = new("Globex Ltd.", "globex");
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRepository<Tenant>> _tenants = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IOutbox> _outbox = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    private UserService CreateService()
    {
        _currentUser.SetupGet(u => u.TenantId).Returns(_acme.Id);
        _tenants.Setup(t => t.GetByIdAsync(_acme.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_acme);
        _hasher.Setup(h => h.Hash(It.IsAny<User>(), It.IsAny<string>())).Returns("hash");

        return new UserService(_users.Object, _tenants.Object, _unitOfWork.Object, _outbox.Object, _hasher.Object,
            _currentUser.Object, new CreateUserRequestValidator(), new UpdateUserRolesRequestValidator());
    }

    private static CreateUserRequest Request(string email) => new(email, "Ayşe Yılmaz", "Passw0rd!", [Role.Personnel]);

    [Fact]
    public async Task Create_WhenEmailExistsInOtherTenant_PublishesEventWithExistingAccount()
    {
        var globexAccount = new User(_globex.Id, "ayse@test.com", "Ayşe Yılmaz", [Role.HR]);
        _users.Setup(u => u.FindAllByEmailAsync("ayse@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UserMembership(globexAccount, _globex)]);

        await CreateService().CreateAsync(Request("ayse@test.com"));

        _outbox.Verify(o => o.Add(It.Is<UserAddedToTenant>(e =>
            e.TenantName == "Acme A.Ş." &&
            e.ExistingAccounts.Count == 1 &&
            e.ExistingAccounts[0].TenantId == _globex.Id)), Times.Once);
    }

    [Fact]
    public async Task Create_WhenEmailExistsInSameTenant_IsConflict()
    {
        var acmeAccount = new User(_acme.Id, "ayse@test.com", "Ayşe Yılmaz", [Role.Personnel]);
        _users.Setup(u => u.FindAllByEmailAsync("ayse@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UserMembership(acmeAccount, _acme)]);

        await Assert.ThrowsAsync<ConflictException>(() => CreateService().CreateAsync(Request("ayse@test.com")));
        _outbox.Verify(o => o.Add(It.IsAny<IntegrationEvent>()), Times.Never);
    }

    [Fact]
    public async Task Create_WhenEmailExistsInOtherTenant_ReusesPassword_AndSendsRoles()
    {
        var globexAccount = new User(_globex.Id, "ayse@test.com", "Ayşe Yılmaz", [Role.HR]);
        globexAccount.SetPasswordHash("globex-hash");
        _users.Setup(u => u.FindAllByEmailAsync("ayse@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UserMembership(globexAccount, _globex)]);
        User? added = null;
        _users.Setup(u => u.Add(It.IsAny<User>())).Callback<User>(u => added = u);

        await CreateService().CreateAsync(new CreateUserRequest("ayse@test.com", "Ayşe Yılmaz", null, [Role.Personnel, Role.HR]));

        Assert.Equal("globex-hash", added!.PasswordHash);
        _outbox.Verify(o => o.Add(It.Is<UserAddedToTenant>(e => e.Roles.SequenceEqual(new[] { "Personnel", "HR" }))), Times.Once);
    }

    [Fact]
    public async Task Create_NewEmailWithoutPassword_Throws()
    {
        _users.Setup(u => u.FindAllByEmailAsync("yeni@test.com", It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            CreateService().CreateAsync(new CreateUserRequest("yeni@test.com", "Yeni Kişi", null, [Role.Personnel])));
    }

    [Fact]
    public async Task UpdateRoles_PublishesRolesChanged()
    {
        var user = new User(_acme.Id, "ayse@test.com", "Ayşe Yılmaz", [Role.Personnel]);
        _users.Setup(u => u.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await CreateService().UpdateRolesAsync(user.Id, new UpdateUserRolesRequest([Role.Personnel, Role.HR]));

        _outbox.Verify(o => o.Add(It.Is<UserRolesChanged>(e => e.UserId == user.Id && e.Roles.Contains("HR"))), Times.Once);
    }
}
