using Expenses.Application.ApprovalRules;
using Expenses.Application.Auth;
using Expenses.Application.Expenses;
using Expenses.Application.Receipts;
using Expenses.Application.Reports;
using Expenses.Application.Users;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Expenses.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<ExpenseService>();
        services.AddScoped<ReceiptService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ApprovalRuleService>();
        services.AddValidatorsFromAssemblyContaining<AuthService>();

        return services;
    }
}
