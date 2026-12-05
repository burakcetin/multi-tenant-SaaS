using Expenses.Api.Auth;
using Expenses.Application.ApprovalRules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("api/approval-rules")]
[Authorize(Roles = RoleNames.Admin)]
public class ApprovalRulesController(ApprovalRuleService ruleService) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ApprovalRuleResponse>> List(CancellationToken ct) => ruleService.ListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<ApprovalRuleResponse>> Create(ApprovalRuleRequest request, CancellationToken ct)
    {
        var rule = await ruleService.CreateAsync(request, ct);
        return Created($"/api/approval-rules/{rule.Id}", rule);
    }

    [HttpPut("{id:guid}")]
    public Task<ApprovalRuleResponse> Update(Guid id, ApprovalRuleRequest request, CancellationToken ct)
        => ruleService.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await ruleService.DeleteAsync(id, ct);
        return NoContent();
    }
}
