using Expenses.Api.Auth;
using Expenses.Application.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("internal/expenses")]
[Authorize(AuthenticationSchemes = InternalApiKeyHandler.SchemeName)]
public class InternalExpensesController(ExpenseService expenseService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public Task<ExpenseResponse> Get(Guid id, CancellationToken ct) => expenseService.GetForInternalAsync(id, ct);
}
