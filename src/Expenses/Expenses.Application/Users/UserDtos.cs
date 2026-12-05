using Expenses.Domain.Entities;
using Expenses.Domain.Enums;

namespace Expenses.Application.Users;

// Password: email başka şirkette kayıtlıysa gerekmez, kişi mevcut şifresiyle girer.
public record CreateUserRequest(string Email, string FullName, string? Password, List<Role> Roles);

public record UpdateUserRolesRequest(List<Role> Roles);

public record UserResponse(Guid Id, string Email, string FullName, IReadOnlyCollection<Role> Roles)
{
    public static UserResponse From(User user) => new(user.Id, user.Email, user.FullName, user.Roles);
}
