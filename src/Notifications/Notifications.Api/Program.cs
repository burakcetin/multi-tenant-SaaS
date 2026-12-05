using Contracts.Internal;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Notifications.Api;
using Notifications.Api.Auth;
using Notifications.Api.Clients;
using Notifications.Api.Handlers;
using Notifications.Api.Hubs;
using Notifications.Api.Messaging;
using Notifications.Api.Middleware;
using Notifications.Api.Persistence;
using Notifications.Api.Sending;

var builder = WebApplication.CreateBuilder(args);
builder.AddTelemetry("notifications-api");
var config = builder.Configuration;

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSwaggerWithJwt();

builder.Services.AddDbContext<NotificationsDbContext>(options =>
    options.UseNpgsql(config.GetConnectionString("NotificationsDb"),
        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema)));
builder.Services.AddHealthChecks().AddDbContextCheck<NotificationsDbContext>();

builder.Services.Configure<RabbitMqOptions>(config.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddHostedService<ExpenseEventsConsumer>();
builder.Services.AddScoped<ExpenseEventHandler>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<INotificationSender, SignalRNotificationSender>();
builder.Services.AddSingleton<IEmailSender, LogEmailSender>();

builder.Services.AddHttpClient<ExpenseApiClient>(client =>
    {
        client.BaseAddress = new Uri(config["ExpenseApi:BaseUrl"]!);
        client.DefaultRequestHeaders.Add(InternalApi.ApiKeyHeader, config["ExpenseApi:ApiKey"]);
    })
    .AddStandardResilienceHandler();

// Token'ı Expense Service üretir; burada sadece doğrulanır.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Açık anahtar Expense Service'in JWKS'inden alınır; bu servis token üretemez.
        options.Authority = config["Jwt:Authority"];
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = config["Jwt:Issuer"],
            ValidAudience = config["Jwt:Audience"],
            NameClaimType = ClaimNames.UserId,
            RoleClaimType = ClaimNames.Role
        };

        // WebSocket isteği header taşıyamaz; SignalR istemcisi token'ı query string ile gönderir.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(NotificationHub.Path))
                    context.Token = token;
                return Task.CompletedTask;
            }
        };
    });

var tenantPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireClaim(ClaimNames.TenantId)
    .Build();
builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(tenantPolicy)
    .SetFallbackPolicy(tenantPolicy);

// Web arayüzü (localhost:5000) bu API'yi ve SignalR hub'ını tarayıcıdan çağırır.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>(NotificationHub.Path);
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
