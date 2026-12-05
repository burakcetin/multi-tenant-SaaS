using Expenses.Domain.Common;

namespace Expenses.Domain.Entities;

public class Tenant : BaseEntity
{
    private Tenant() { }

    public Tenant(string name, string code)
    {
        Name = name;
        Code = code.Trim().ToLowerInvariant();
    }

    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
}
