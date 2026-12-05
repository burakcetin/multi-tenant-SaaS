using System.Reflection;
using Expenses.Application.Abstractions;
using Expenses.Domain.Common;
using Expenses.Domain.Entities;
using Expenses.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Expenses.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser) : DbContext(options)
{
    // Notification Service ile aynı veritabanı, ayrı schema ve ayrı DB kullanıcısı.
    public const string Schema = "expenses";

    public const string TenantFilter = "Tenant";
    public const string SoftDeleteFilter = "SoftDelete";

    private static readonly MethodInfo TenantFiltersMethod =
        typeof(AppDbContext).GetMethod(nameof(ApplyTenantFilters), BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static readonly MethodInfo SoftDeleteFilterMethod =
        typeof(AppDbContext).GetMethod(nameof(ApplySoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ApprovalRule> ApprovalRules => Set<ApprovalRule>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    // Filter içinde context property'si kullanıldığı için EF her sorguda güncel değeri parametre olarak geçer.
    private Guid? CurrentTenantId => currentUser.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Filter lambda'ları tipli olmak zorunda; yeni eklenen entity'ler de otomatik filtrelenir.
        foreach (var clrType in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType).ToList())
        {
            // Id'ler domain'de üretilir. Bu olmadan EF, navigation'a eklenen yeni child'ı (ör. onay kaydı)
            // mevcut kayıt sanıp INSERT yerine UPDATE dener.
            if (typeof(BaseEntity).IsAssignableFrom(clrType))
                modelBuilder.Entity(clrType).Property(nameof(BaseEntity.Id)).ValueGeneratedNever();

            if (typeof(TenantEntity).IsAssignableFrom(clrType))
                TenantFiltersMethod.MakeGenericMethod(clrType).Invoke(this, [modelBuilder]);
            else if (typeof(BaseEntity).IsAssignableFrom(clrType))
                SoftDeleteFilterMethod.MakeGenericMethod(clrType).Invoke(null, [modelBuilder]);
        }
    }

    private void ApplyTenantFilters<T>(ModelBuilder modelBuilder) where T : TenantEntity
    {
        var entity = modelBuilder.Entity<T>();
        entity.HasQueryFilter(TenantFilter, e => e.TenantId == CurrentTenantId);
        entity.HasQueryFilter(SoftDeleteFilter, e => !e.IsDeleted);
    }

    private static void ApplySoftDeleteFilter<T>(ModelBuilder modelBuilder) where T : BaseEntity
        => modelBuilder.Entity<T>().HasQueryFilter(SoftDeleteFilter, e => !e.IsDeleted);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ApplyAuditRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void ApplyAuditRules()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(e => e.CreatedAt).CurrentValue = now;
                    entry.Property(e => e.CreatedBy).CurrentValue = currentUser.UserId;
                    break;

                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Property(e => e.IsDeleted).CurrentValue = true;
                    entry.Property(e => e.DeletedAt).CurrentValue = now;
                    entry.Property(e => e.DeletedBy).CurrentValue = currentUser.UserId;
                    break;
            }

            if (entry.Entity is TenantEntity && entry.State is EntityState.Added or EntityState.Modified)
                EnsureTenant(entry);
        }
    }

    private void EnsureTenant(EntityEntry<BaseEntity> entry)
    {
        var tenantId = entry.Property<Guid>(nameof(TenantEntity.TenantId));

        if (tenantId.CurrentValue == Guid.Empty)
            tenantId.CurrentValue = CurrentTenantId ?? throw new InvalidOperationException("TenantId çözümlenemedi.");
        else if (CurrentTenantId is { } current && tenantId.CurrentValue != current)
            throw new InvalidOperationException("Başka bir tenant'a ait kayıt yazılamaz.");
    }
}
