using Expenses.Application.Abstractions;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence;

public class DbSeeder(AppDbContext db, IPasswordHasher passwordHasher)
{
    public const string DefaultPassword = "Passw0rd!";

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);

        if (await db.Tenants.IgnoreQueryFilters().AnyAsync(ct))
            return;

        foreach (var (code, name) in new[] { ("acme", "Acme A.Ş."), ("globex", "Globex Ltd.") })
        {
            var tenant = new Tenant(name, code);
            db.Tenants.Add(tenant);

            AddUser(tenant.Id, $"admin@{code}.test", "Admin Kullanıcı", Role.Admin);
            AddUser(tenant.Id, $"hr@{code}.test", "İK Kullanıcı", Role.HR);
            AddUser(tenant.Id, $"yonetici@{code}.test", "İK ve Admin Kullanıcı", Role.HR, Role.Admin);
            AddUser(tenant.Id, $"personel@{code}.test", "Personel Bir", Role.Personnel);

            // Aynı email iki tenant'ta ayrı hesap: Acme'de personel, Globex'te HR. Login sonrası tenant değiştirir.
            AddUser(tenant.Id, "personel2@test.com", "Personel İki", code == "acme" ? Role.Personnel : Role.HR);

            // Başlangıç onay kuralları; Admin /api/approval-rules ile değiştirebilir.
            db.ApprovalRules.Add(new ApprovalRule(tenant.Id, 0m, [Role.HR]));
            db.ApprovalRules.Add(new ApprovalRule(tenant.Id, 5000m, [Role.HR, Role.Admin]));
        }

        await db.SaveChangesAsync(ct);
    }

    private void AddUser(Guid tenantId, string email, string fullName, params Role[] roles)
    {
        var user = new User(tenantId, email, fullName, roles);
        user.SetPasswordHash(passwordHasher.Hash(user, DefaultPassword));
        db.Users.Add(user);
    }
}
