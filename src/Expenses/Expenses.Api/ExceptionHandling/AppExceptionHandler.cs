using Expenses.Application.Common;
using Expenses.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Api.ExceptionHandling;

public class AppExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationException ex => new HttpValidationProblemDetails(
                ex.Errors.GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Doğrulama hatası."
            },
            DomainException ex => Create(StatusCodes.Status400BadRequest, ex.Message),
            BusinessRuleException ex => Create(StatusCodes.Status400BadRequest, ex.Message),
            NotFoundException ex => Create(StatusCodes.Status404NotFound, ex.Message),
            ForbiddenException ex => Create(StatusCodes.Status403Forbidden, ex.Message),
            ConflictException ex => Create(StatusCodes.Status409Conflict, ex.Message),
            ExternalServiceException ex => Create(StatusCodes.Status503ServiceUnavailable, ex.Message),
            DbUpdateConcurrencyException => Create(StatusCodes.Status409Conflict, "Kayıt başka bir kullanıcı tarafından değiştirildi."),
            _ => null
        };

        if (problem is null)
            return false;

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails Create(int status, string title) => new() { Status = status, Title = title };
}
