using Expenses.Application.Common;
using Expenses.Application.Expenses;
using Expenses.Domain.Entities;

namespace Expenses.Application.Abstractions;

public record UserTotal(Guid UserId, int Count, decimal TotalTry);

public interface IExpenseRepository : IRepository<Expense>
{
    Task<Expense?> GetWithApprovalsAsync(Guid id, CancellationToken ct = default);

    // employeeId: sadece o kişinin talepleri. approvedBy: sadece o kişinin onay verdiği talepler.
    Task<PagedResult<Expense>> ListAsync(ExpenseQuery query, Guid? employeeId, Guid? approvedBy, CancellationToken ct = default);

    // Ay içindeki onaylar, onaylayana göre (her adım ayrı sayılır).
    Task<List<UserTotal>> GetApprovalsByApproverAsync(DateTime from, DateTime to, CancellationToken ct = default);

    // Ay içinde son onayı verilen talepler, talep sahibine göre.
    Task<List<UserTotal>> GetApprovedByEmployeeAsync(DateTime from, DateTime to, CancellationToken ct = default);
}
