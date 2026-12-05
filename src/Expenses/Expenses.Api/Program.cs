using System.Text.Json.Serialization;
using Expenses.Api.Auth;
using Expenses.Api;
using Expenses.Api.ExceptionHandling;
using Expenses.Api.Middleware;
using Expenses.Application;
using Expenses.Application.Abstractions;
using Expenses.Application.Auth;
using Expenses.Infrastructure;
using Expenses.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.AddTelemetry("expenses-api");

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddSwaggerWithJwt();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
var jwt = jwtSection.Get<JwtOptions>()!;
builder.Services.Configure<JwtOptions>(jwtSection);

var signingKeys = SigningKeyProvider.Create(jwt.PrivateKeyPath);
builder.Services.AddSingleton(signingKeys);
builder.Services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = signingKeys.PrivateKey,
            NameClaimType = AppClaims.UserId,
            RoleClaimType = AppClaims.Role
        };
    })
    .AddScheme<InternalApiKeyOptions, InternalApiKeyHandler>(InternalApiKeyHandler.SchemeName,
        options => options.ApiKey = builder.Configuration["InternalApi:ApiKey"] ?? "");

// Varsayılan olarak her endpoint kimlik doğrulaması ve tenant claim'i ister.
var tenantPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireClaim(AppClaims.TenantId)
    .Build();
builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(tenantPolicy)
    .SetFallbackPolicy(tenantPolicy);

// Web arayüzü (localhost:5000) bu API'yi tarayıcıdan çağırır.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (signingKeys.IsEphemeral)
    app.Logger.LogWarning("Jwt:PrivateKeyPath tanımlı değil; geçici RSA anahtarı üretildi. Restart sonrası eski token'lar geçersiz olur.");

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();

    // Authorization'dan önce: fallback policy Swagger UI'ı kilitlemesin.
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapJwks();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
