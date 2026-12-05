using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Expenses;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence.Repositories;

public class ExpenseRepository(AppDbContext db) : Repository<Expense>(db), IExpenseRepository
{
    public Task<Expense?> GetWithApprovalsAsync(Guid id, CancellationToken ct = default)
        => Set.Include(e => e.Approvals).FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<PagedResult<Expense>> ListAsync(ExpenseQuery query, Guid? employeeId, Guid? approvedBy, CancellationToken ct = default)
    {
        var expenses = Set.AsNoTracking();

        if (employeeId is { } id)
            expenses = expenses.Where(e => e.EmployeeId == id);
        if (approvedBy is { } approverId)
            expenses = expenses.Where(e => e.Approvals.Any(a => a.ApproverId == approverId && a.Decision == ApprovalDecision.Approved));
        if (query.Status is { } status)
            expenses = expenses.Where(e => e.Status == status);
        if (query.Category is { } category)
            expenses = expenses.Where(e => e.Category == category);
        if (query.From is { } from)
            expenses = expenses.Where(e => e.CreatedAt >= from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (query.To is { } to)
            expenses = expenses.Where(e => e.CreatedAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        var total = await expenses.CountAsync(ct);
        var items = await expenses
            .OrderByDescending(e => e.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Expense>(items, query.Page, query.PageSize, total);
    }

    // "from" sorgu ifadesinde anahtar kelime olduğu için parametre adı start/end.
    public Task<List<UserTotal>> GetApprovalsByApproverAsync(DateTime start, DateTime end, CancellationToken ct = default)
        => (from a in Db.Set<ExpenseApprovalHistory>()
            join e in Set on a.ExpenseId equals e.Id
            where a.Decision == ApprovalDecision.Approved && a.DecidedAt >= start && a.DecidedAt < end
            group e by a.ApproverId into g
            select new UserTotal(g.Key, g.Count(), g.Sum(e => e.AmountInTry ?? 0)))
            .ToListAsync(ct);

    public Task<List<UserTotal>> GetApprovedByEmployeeAsync(DateTime start, DateTime end, CancellationToken ct = default)
        => Set
            .Where(e => e.Status == ExpenseStatus.Approved
                        && e.Approvals.Max(a => a.DecidedAt) >= start
                        && e.Approvals.Max(a => a.DecidedAt) < end)
            .GroupBy(e => e.EmployeeId)
            .Select(g => new UserTotal(g.Key, g.Count(), g.Sum(e => e.AmountInTry ?? 0)))
            .ToListAsync(ct);
}
