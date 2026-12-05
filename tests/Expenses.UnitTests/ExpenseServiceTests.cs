using Contracts.Events;
using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Expenses;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Moq;

namespace Expenses.UnitTests;

public class ExpenseServiceTests
{
    private static readonly Guid Tenant = Guid.NewGuid();

    private readonly Mock<IExpenseRepository> _expenses = new();
    private readonly Mock<IReceiptRepository> _receipts = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IApprovalRuleRepository> _rules = new();
    private readonly Mock<IExchangeRateProvider> _exchangeRates = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IOutbox> _outbox = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    private ExpenseService CreateService(Guid userId, params Role[] roles)
    {
        _currentUser.SetupGet(u => u.UserId).Returns(userId);
        _currentUser.SetupGet(u => u.Roles).Returns(roles);
        _currentUser.Setup(u => u.IsInRole(It.IsAny<Role>())).Returns<Role>(role => roles.Contains(role));

        _rules.Setup(r => r.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new ApprovalRule(Tenant, 0m, [Role.HR]),
            new ApprovalRule(Tenant, 5000m, [Role.HR, Role.Admin])
        ]);

        _exchangeRates.Setup(r => r.GetTryRateAsync(Currency.USD, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRate(40m, new DateOnly(2026, 12, 4)));

        return new ExpenseService(_expenses.Object, _receipts.Object, _users.Object, _rules.Object, _unitOfWork.Object, _outbox.Object, _currentUser.Object,
            _exchangeRates.Object, new ExpenseRequestValidator(), new ExpenseQueryValidator());
    }

    private Expense ArrangeSubmittedExpense(params Role[] steps)
    {
        var expense = new Expense(Guid.NewGuid(), ExpenseCategory.Travel, 1000m, Currency.TRY, "Müşteri ziyareti için uçak bileti");
        expense.Submit(1m, new DateOnly(2026, 12, 4), steps, DateTime.UtcNow);
        _expenses.Setup(r => r.GetWithApprovalsAsync(expense.Id, It.IsAny<CancellationToken>())).ReturnsAsync(expense);
        return expense;
    }

    [Fact]
    public async Task Submit_PicksRuleByTryAmount_AndNotifiesFirstApprover()
    {
        var employee = Guid.NewGuid();
        var service = CreateService(employee, Role.Personnel);

        // 150 USD x 40 = 6.000 TL -> 5.000 eşikli kural
        var expense = new Expense(employee, ExpenseCategory.Travel, 150m, Currency.USD, "Konferans kayıt ücreti ödemesi");
        _expenses.Setup(r => r.GetByIdAsync(expense.Id, It.IsAny<CancellationToken>())).ReturnsAsync(expense);

        await service.SubmitAsync(expense.Id);

        Assert.Equal(6000m, expense.AmountInTry);
        Assert.Equal(40m, expense.ExchangeRate);
        Assert.Equal([Role.HR, Role.Admin], expense.ApprovalSteps);
        _outbox.Verify(o => o.Add(It.Is<ExpenseCreated>(e => e.ApproverRole == "HR")), Times.Once);
    }

    [Fact]
    public async Task Approve_FinalStep_PublishesExpenseApproved()
    {
        var expense = ArrangeSubmittedExpense(Role.HR);
        var service = CreateService(Guid.NewGuid(), Role.HR);

        await service.ApproveAsync(expense.Id);

        _outbox.Verify(o => o.Add(It.Is<ExpenseApproved>(e => e.ExpenseId == expense.Id)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Approve_IntermediateStep_NotifiesNextApprover_NotEmployee()
    {
        var expense = ArrangeSubmittedExpense(Role.HR, Role.Admin);
        var service = CreateService(Guid.NewGuid(), Role.HR);

        await service.ApproveAsync(expense.Id);

        Assert.Equal(ExpenseStatus.Pending, expense.Status);
        _outbox.Verify(o => o.Add(It.Is<ExpenseStepApproved>(e => e.NextApproverRole == "Admin")), Times.Once);
        _outbox.Verify(o => o.Add(It.IsAny<ExpenseApproved>()), Times.Never);
    }

    private Receipt ArrangeReceipt(Guid uploadedBy, ReceiptFields fields)
    {
        var receipt = new Receipt(uploadedBy, "fis.jpg", "image/jpeg", [0xFF, 0xD8, 0xFF], "ocr", fields);
        _receipts.Setup(r => r.GetByIdAsync(receipt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(receipt);
        return receipt;
    }

    [Fact]
    public async Task Create_WithReceiptUsedBefore_KeepsIt_ButMarksDuplicate()
    {
        var employee = Guid.NewGuid();
        var service = CreateService(employee, Role.Personnel);
        var receipt = ArrangeReceipt(employee, new ReceiptFields(null, null, "IH", "265989", null));
        var earlierExpense = Guid.NewGuid();
        _receipts.Setup(r => r.FindExpenseByDuplicateKeyAsync("SN:IH-265989", It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(earlierExpense);

        var result = await service.CreateAsync(
            new ExpenseRequest(ExpenseCategory.Travel, 12m, Currency.TRY, "Havalimanı dönüşü taksi ücreti", receipt.Id));

        Assert.Equal(receipt.Id, result.ReceiptId);
        Assert.Equal(earlierExpense, result.DuplicateReceiptExpenseId);
    }

    [Fact]
    public async Task Create_WithSomeoneElsesReceipt_Throws()
    {
        var service = CreateService(Guid.NewGuid(), Role.Personnel);
        var receipt = ArrangeReceipt(Guid.NewGuid(), ReceiptFields.Empty);

        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(
            new ExpenseRequest(ExpenseCategory.Travel, 12m, Currency.TRY, "Havalimanı dönüşü taksi ücreti", receipt.Id)));
    }
}
