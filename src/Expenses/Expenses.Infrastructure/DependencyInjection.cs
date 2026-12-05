using Expenses.Application.Abstractions;
using Expenses.Infrastructure.ExchangeRates;
using Expenses.Infrastructure.Messaging;
using Expenses.Infrastructure.Ocr;
using Expenses.Infrastructure.Outbox;
using Expenses.Infrastructure.Persistence;
using Expenses.Infrastructure.Persistence.Repositories;
using Expenses.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Expenses.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("ExpensesDb"),
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", AppDbContext.Schema)));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<IApprovalRuleRepository, ApprovalRuleRepository>();
        services.AddScoped<IReceiptRepository, ReceiptRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<DbSeeder>();

        services.AddMemoryCache();
        services.AddHttpClient<IExchangeRateProvider, TcmbExchangeRateProvider>(client =>
            {
                client.BaseAddress = new Uri(configuration["Tcmb:BaseUrl"] ?? "https://www.tcmb.gov.tr/kurlar/");
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ExpenseManagement/1.0");
            })
            .AddStandardResilienceHandler();

        // Retry yok: OCR opsiyonel, hata durumunda kullanıcı alanları elle girer.
        services.AddHttpClient<IReceiptReader, OcrServiceReceiptReader>(client =>
        {
            client.BaseAddress = new Uri(configuration["Ocr:BaseUrl"] ?? "http://localhost:5003/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddScoped<IOutbox, OutboxWriter>();
        services.AddHostedService<OutboxDispatcher>();

        return services;
    }
}
