using Expenses.Domain.Common;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;

namespace Expenses.UnitTests;

public class ExpenseApprovalTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly RateDate = new(2026, 12, 1);
    private static readonly Guid Employee = Guid.NewGuid();
    private static readonly Guid HrUser = Guid.NewGuid();
    private static readonly Guid AdminUser = Guid.NewGuid();

    private static Expense SubmittedExpense(params Role[] steps)
    {
        var expense = new Expense(Employee, ExpenseCategory.Travel, 1000m, Currency.TRY, "Müşteri ziyareti için uçak bileti");
        expense.Submit(1m, RateDate, steps, Now);
        return expense;
    }

    [Fact]
    public void SingleStep_ApprovalCompletesExpense()
    {
        var expense = SubmittedExpense(Role.HR);

        expense.Approve(HrUser, [Role.HR], Now);

        Assert.Equal(ExpenseStatus.Approved, expense.Status);
        Assert.Null(expense.CurrentApproverRole);
    }

    [Fact]
    public void TwoSteps_AreApprovedInOrder()
    {
        var expense = SubmittedExpense(Role.HR, Role.Admin);

        expense.Approve(HrUser, [Role.HR], Now);
        Assert.Equal(ExpenseStatus.Pending, expense.Status);
        Assert.Equal(Role.Admin, expense.CurrentApproverRole);

        expense.Approve(AdminUser, [Role.Admin], Now);
        Assert.Equal(ExpenseStatus.Approved, expense.Status);
        Assert.Equal([1, 2], expense.Approvals.Select(a => a.StepNo));
        Assert.Equal([Role.HR, Role.Admin], expense.Approvals.Select(a => a.Role));
    }

    [Fact]
    public void Owner_CannotApproveOwnExpense()
    {
        var expense = SubmittedExpense(Role.HR);

        Assert.Throws<DomainException>(() => expense.Approve(Employee, [Role.HR], Now));
    }

    [Fact]
    public void WrongRole_CannotApproveStep()
    {
        var expense = SubmittedExpense(Role.HR);

        Assert.Throws<DomainException>(() => expense.Approve(AdminUser, [Role.Admin], Now));
    }

    [Fact]
    public void SamePerson_CannotApproveTwoSteps()
    {
        var expense = SubmittedExpense(Role.HR, Role.Admin);
        var hrAndAdmin = Guid.NewGuid();

        expense.Approve(hrAndAdmin, [Role.HR, Role.Admin], Now);

        Assert.Throws<DomainException>(() => expense.Approve(hrAndAdmin, [Role.HR, Role.Admin], Now));
    }

    [Fact]
    public void SameRoleTwice_NeedsTwoDifferentPeople()
    {
        var expense = SubmittedExpense(Role.HR, Role.HR);
        var secondHr = Guid.NewGuid();

        expense.Approve(HrUser, [Role.HR], Now);
        Assert.Throws<DomainException>(() => expense.Approve(HrUser, [Role.HR], Now));

        expense.Approve(secondHr, [Role.HR], Now);
        Assert.Equal(ExpenseStatus.Approved, expense.Status);
    }

    [Fact]
    public void Reject_WithShortReason_Throws()
    {
        var expense = SubmittedExpense(Role.HR);

        Assert.Throws<DomainException>(() => expense.Reject(HrUser, [Role.HR], "kısa", Now));
        Assert.Equal(ExpenseStatus.Pending, expense.Status);
    }

    [Fact]
    public void Reject_SetsStatusAndReason()
    {
        var expense = SubmittedExpense(Role.HR, Role.Admin);

        expense.Reject(HrUser, [Role.HR], "Fatura eksik, lütfen ekleyin", Now);

        Assert.Equal(ExpenseStatus.Rejected, expense.Status);
        Assert.Equal("Fatura eksik, lütfen ekleyin", expense.RejectionReason);
    }

    [Fact]
    public void Draft_CannotBeApproved_AndSubmitted_CannotBeUpdated()
    {
        var draft = new Expense(Employee, ExpenseCategory.Other, 100m, Currency.TRY, "Ofis için kırtasiye malzemesi");
        Assert.Throws<DomainException>(() => draft.Approve(HrUser, [Role.HR], Now));

        var submitted = SubmittedExpense(Role.HR);
        Assert.Throws<DomainException>(() => submitted.Update(ExpenseCategory.Other, 50m, Currency.TRY, "Güncellenmiş açıklama metni burada"));
    }

    [Fact]
    public void Submit_WithoutSteps_Throws()
    {
        var draft = new Expense(Employee, ExpenseCategory.Other, 100m, Currency.TRY, "Ofis için kırtasiye malzemesi");

        Assert.Throws<DomainException>(() => draft.Submit(1m, RateDate, [], Now));
    }

    [Fact]
    public void Submit_StoresRateAndTryAmount()
    {
        var expense = new Expense(Employee, ExpenseCategory.Travel, 100m, Currency.USD, "Konferans kayıt ücreti ödemesi");

        expense.Submit(50.8084m, RateDate, [Role.HR], Now);

        Assert.Equal(50.8084m, expense.ExchangeRate);
        Assert.Equal(RateDate, expense.ExchangeRateDate);
        Assert.Equal(5080.84m, expense.AmountInTry);
    }
}
