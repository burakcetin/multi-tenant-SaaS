using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Expenses;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Expenses.Infrastructure.Persistence;
using Expenses.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Expenses.UnitTests;

// BR-6: personel sadece kendi talepleri, HR/Admin tümü; tarih, statü, kategori filtresi ve sayfalama.
public class ExpenseQueryTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Ayse = Guid.NewGuid();
    private static readonly Guid Mehmet = Guid.NewGuid();
    private static readonly Guid Hr = Guid.NewGuid();

    private readonly ExpenseRepository _repository;

    public ExpenseQueryTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(u => u.TenantId).Returns(Tenant);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new AppDbContext(options, currentUser.Object);
        _repository = new ExpenseRepository(db);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        var draft = New(Ayse, ExpenseCategory.Travel);
        var pending = New(Ayse, ExpenseCategory.Supplies);
        pending.Submit(1m, today, [Role.HR], now);
        var approved = New(Mehmet, ExpenseCategory.Training);
        approved.Submit(1m, today, [Role.HR], now);
        approved.Approve(Hr, [Role.HR], now);

        db.Expenses.AddRange(draft, pending, approved);
        db.SaveChanges();
    }

    private static Expense New(Guid employee, ExpenseCategory category)
        => new(employee, category, 100m, Currency.TRY, "Test için oluşturulan harcama talebi");

    private Task<PagedResult<Expense>> List(ExpenseQuery query, Guid? employeeId = null, Guid? approvedBy = null)
        => _repository.ListAsync(query, employeeId, approvedBy);

    [Fact]
    public async Task Personnel_SeesOnlyOwnExpenses()
    {
        var result = await List(new ExpenseQuery(), employeeId: Ayse);

        Assert.Equal(2, result.TotalCount);
        Assert.All(result.Items, e => Assert.Equal(Ayse, e.EmployeeId));
    }

    [Fact]
    public async Task HrOrAdmin_SeesAllExpensesOfTenant()
        => Assert.Equal(3, (await List(new ExpenseQuery())).TotalCount);

    [Fact]
    public async Task Filters_ByStatusAndCategory()
    {
        var pending = await List(new ExpenseQuery { Status = ExpenseStatus.Pending });
        var training = await List(new ExpenseQuery { Category = ExpenseCategory.Training });

        Assert.Equal(ExpenseCategory.Supplies, Assert.Single(pending.Items).Category);
        Assert.Equal(ExpenseStatus.Approved, Assert.Single(training.Items).Status);
    }

    [Fact]
    public async Task Filters_ByDate()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.Equal(3, (await List(new ExpenseQuery { From = today, To = today })).TotalCount);
        Assert.Equal(0, (await List(new ExpenseQuery { From = today.AddDays(1) })).TotalCount);
    }

    [Fact]
    public async Task Pagination_ReturnsRequestedPage_AndTotalCount()
    {
        var result = await List(new ExpenseQuery { Page = 2, PageSize = 2 });

        Assert.Single(result.Items);
        Assert.Equal(3, result.TotalCount);
    }

    [Fact]
    public async Task ApprovedBy_ReturnsOnlyExpensesApprovedByThatUser()
    {
        var result = await List(new ExpenseQuery(), approvedBy: Hr);

        Assert.Equal(Mehmet, Assert.Single(result.Items).EmployeeId);
    }
}
