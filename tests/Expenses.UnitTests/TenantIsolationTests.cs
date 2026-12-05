using Expenses.Application.Abstractions;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Expenses.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Expenses.UnitTests;

public class TenantIsolationTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private AppDbContext CreateContext(Guid tenantId)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(u => u.TenantId).Returns(tenantId);
        currentUser.SetupGet(u => u.UserId).Returns(Guid.NewGuid());

        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_databaseName).Options;
        return new AppDbContext(options, currentUser.Object);
    }

    private async Task<Guid> AddExpenseAsync(Guid tenantId)
    {
        await using var db = CreateContext(tenantId);
        var expense = new Expense(Guid.NewGuid(), ExpenseCategory.Travel, 100m, Currency.TRY, "Müşteri ziyareti için taksi ücreti");
        db.Expenses.Add(expense);
        await db.SaveChangesAsync();
        return expense.Id;
    }

    [Fact]
    public async Task NewEntity_GetsTenantIdFromCurrentUser()
    {
        var id = await AddExpenseAsync(TenantA);

        await using var db = CreateContext(TenantA);
        var expense = await db.Expenses.SingleAsync(e => e.Id == id);

        Assert.Equal(TenantA, expense.TenantId);
    }

    [Fact]
    public async Task Tenant_CannotSeeOtherTenantsData()
    {
        await AddExpenseAsync(TenantA);

        await using var db = CreateContext(TenantB);

        Assert.Empty(await db.Expenses.ToListAsync());
    }

    [Fact]
    public async Task Tenant_CannotWriteOtherTenantsData()
    {
        var id = await AddExpenseAsync(TenantA);

        await using var db = CreateContext(TenantB);
        var expense = await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == id);
        expense.Update(ExpenseCategory.Other, 1m, Currency.TRY, "Başka tenant'ın kaydını değiştirme denemesi");

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Delete_IsSoftDelete()
    {
        var id = await AddExpenseAsync(TenantA);

        await using (var db = CreateContext(TenantA))
        {
            db.Expenses.Remove(await db.Expenses.SingleAsync(e => e.Id == id));
            await db.SaveChangesAsync();
        }

        await using (var db = CreateContext(TenantA))
        {
            Assert.Empty(await db.Expenses.ToListAsync());

            var deleted = await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == id);
            Assert.True(deleted.IsDeleted);
            Assert.NotNull(deleted.DeletedAt);
        }
    }
}
