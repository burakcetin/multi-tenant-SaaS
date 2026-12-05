using Contracts.Events;
using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using FluentValidation;

namespace Expenses.Application.Users;

public class UserService(
    IUserRepository users,
    IRepository<Tenant> tenants,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRolesRequest> rolesValidator)
{
    public async Task<IReadOnlyList<UserResponse>> ListAsync(CancellationToken ct = default)
        => (await users.ListAsync(ct)).Select(UserResponse.From).ToList();

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        var tenantId = currentUser.TenantId!.Value;

        // Aynı email'in tüm tenant'lardaki hesapları: bu tenant'ta varsa çakışma, başkalarında varsa bilgilendirme.
        var accounts = await users.FindAllByEmailAsync(request.Email, ct);
        if (accounts.Any(a => a.Tenant.Id == tenantId))
            throw new ConflictException("Bu email adresi bu şirkette zaten kayıtlı.");

        var tenant = await tenants.GetByIdAsync(tenantId, ct) ?? throw new NotFoundException("Şirket bulunamadı.");

        var user = new User(tenantId, request.Email, request.FullName, request.Roles);

        // Kimlik email'dir: başka şirkette hesabı olan kişi aynı şifreyle girer, böylece login'de yeni şirket de listelenir.
        if (accounts.Count > 0)
            user.SetPasswordHash(accounts[0].User.PasswordHash);
        else if (string.IsNullOrEmpty(request.Password))
            throw new BusinessRuleException("Yeni kullanıcı için şifre zorunludur.");
        else
            user.SetPasswordHash(passwordHasher.Hash(user, request.Password));

        users.Add(user);

        outbox.Add(new UserAddedToTenant(
            user.Id, user.Email, user.FullName, tenant.Name, RoleNames(user.Roles),
            accounts.Select(a => new TenantAccount(a.Tenant.Id, a.User.Id)).ToList())
        {
            TenantId = tenantId
        });

        await unitOfWork.SaveChangesAsync(ct);

        return UserResponse.From(user);
    }

    public async Task<UserResponse> UpdateRolesAsync(Guid id, UpdateUserRolesRequest request, CancellationToken ct = default)
    {
        await rolesValidator.ValidateAndThrowAsync(request, ct);

        var user = await GetAsync(id, ct);

        if (user.Id == currentUser.UserId && !request.Roles.Contains(Role.Admin))
            throw new BusinessRuleException("Kendi Admin rolünüzü kaldıramazsınız.");

        var tenant = await tenants.GetByIdAsync(user.TenantId, ct) ?? throw new NotFoundException("Şirket bulunamadı.");

        user.SetRoles(request.Roles);
        outbox.Add(new UserRolesChanged(user.Id, tenant.Name, RoleNames(user.Roles)) { TenantId = user.TenantId });
        await unitOfWork.SaveChangesAsync(ct);

        return UserResponse.From(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var user = await GetAsync(id, ct);

        if (user.Id == currentUser.UserId)
            throw new BusinessRuleException("Kendi hesabınızı silemezsiniz.");

        users.Remove(user);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private static List<string> RoleNames(IEnumerable<Role> roles) => roles.Select(r => r.ToString()).ToList();

    private async Task<User> GetAsync(Guid id, CancellationToken ct)
        => await users.GetByIdAsync(id, ct) ?? throw new NotFoundException("Kullanıcı bulunamadı.");
}
