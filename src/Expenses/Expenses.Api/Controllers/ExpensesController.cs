using Expenses.Api.Auth;
using Expenses.Application.Common;
using Expenses.Application.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("api/expenses")]
public class ExpensesController(ExpenseService expenseService) : ControllerBase
{
    // Personel sadece kendi taleplerini, HR/Admin tenant'taki tüm talepleri görür.
    [HttpGet]
    public Task<PagedResult<ExpenseResponse>> List([FromQuery] ExpenseQuery query, CancellationToken ct)
        => expenseService.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<ExpenseDetailResponse> Get(Guid id, CancellationToken ct)
        => expenseService.GetAsync(id, ct);

    [HttpGet("{id:guid}/receipt")]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken ct)
    {
        var receipt = await expenseService.GetReceiptAsync(id, ct);
        return File(receipt.Content, receipt.ContentType, receipt.FileName);
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Personnel)]
    public async Task<ActionResult<ExpenseResponse>> Create(ExpenseRequest request, CancellationToken ct)
    {
        var expense = await expenseService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = expense.Id }, expense);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = RoleNames.Personnel)]
    public Task<ExpenseResponse> Update(Guid id, ExpenseRequest request, CancellationToken ct)
        => expenseService.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = RoleNames.Personnel)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await expenseService.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = RoleNames.Personnel)]
    public Task<ExpenseResponse> Submit(Guid id, CancellationToken ct)
        => expenseService.SubmitAsync(id, ct);

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = RoleNames.HrOrAdmin)]
    public Task<ExpenseDetailResponse> Approve(Guid id, CancellationToken ct)
        => expenseService.ApproveAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = RoleNames.HrOrAdmin)]
    public Task<ExpenseDetailResponse> Reject(Guid id, RejectExpenseRequest request, CancellationToken ct)
        => expenseService.RejectAsync(id, request, ct);
}
