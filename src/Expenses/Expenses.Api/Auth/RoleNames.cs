using Expenses.Domain.Enums;

namespace Expenses.Api.Auth;

// [Authorize(Roles = ...)] sabit string istediği için.
public static class RoleNames
{
    public const string Admin = nameof(Role.Admin);
    public const string HR = nameof(Role.HR);
    public const string Personnel = nameof(Role.Personnel);
    public const string HrOrAdmin = HR + "," + Admin;
}
