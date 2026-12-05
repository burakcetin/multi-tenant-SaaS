using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Contracts.Events;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Notifications.Api.Clients;
using Notifications.Api.Handlers;
using Notifications.Api.Persistence;
using Notifications.Api.Sending;

namespace Notifications.UnitTests;

// BR-5: talep oluşturuldu -> onaycı role, onaylandı / reddedildi -> personele bildirim. Mesaj tekrar gelirse tek bildirim.
public class ExpenseEventHandlerTests
{
    private static readonly Guid Tenant = Guid.NewGuid();

    private readonly NotificationsDbContext _db;
    private readonly Mock<INotificationSender> _sender = new();
    private readonly Mock<IEmailSender> _email = new();
    private readonly StubExpenseApi _expenseApi = new();
    private readonly ExpenseEventHandler _handler;

    public ExpenseEventHandlerTests()
    {
        var options = new DbContextOptionsBuilder<NotificationsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new NotificationsDbContext(options, new HttpContextAccessor());

        var client = new ExpenseApiClient(new HttpClient(_expenseApi) { BaseAddress = new Uri("http://expenses-api/") },
            NullLogger<ExpenseApiClient>.Instance);

        _handler = new ExpenseEventHandler(_db, client, _sender.Object, _email.Object, NullLogger<ExpenseEventHandler>.Instance);
    }

    private Task HandleAsync(IntegrationEvent e) => _handler.HandleAsync(
        ExpenseEventRouting.RoutingKeyFor(e), JsonSerializer.Serialize(e, e.GetType(), JsonSerializerOptions.Web), CancellationToken.None);

    // Consumer'da HttpContext olmadığı için tenant filtresi sorguda kapatılır.
    private List<Notification> Saved() => _db.Notifications.IgnoreQueryFilters().ToList();

    [Fact]
    public async Task ExpenseCreated_NotifiesApproverRole_WithExpenseDetails()
    {
        await HandleAsync(new ExpenseCreated(Guid.NewGuid(), Guid.NewGuid(), "HR") { TenantId = Tenant });

        var notification = Assert.Single(Saved());
        Assert.Equal("HR", notification.RecipientRole);
        Assert.Null(notification.RecipientUserId);
        Assert.Equal(Tenant, notification.TenantId);
        Assert.Contains("TRY", notification.Message); // detay Expense Service'ten HTTP ile alındı
        _sender.Verify(s => s.SendAsync(notification, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExpenseApproved_NotifiesEmployee()
    {
        var employee = Guid.NewGuid();

        await HandleAsync(new ExpenseApproved(Guid.NewGuid(), employee, Guid.NewGuid()) { TenantId = Tenant });

        var notification = Assert.Single(Saved());
        Assert.Equal(employee, notification.RecipientUserId);
        Assert.Equal(nameof(ExpenseApproved), notification.Type);
    }

    [Fact]
    public async Task ExpenseRejected_NotifiesEmployee_WithReason()
    {
        var employee = Guid.NewGuid();

        await HandleAsync(new ExpenseRejected(Guid.NewGuid(), employee, Guid.NewGuid(), "Fiş eksik, lütfen ekleyin") { TenantId = Tenant });

        var notification = Assert.Single(Saved());
        Assert.Equal(employee, notification.RecipientUserId);
        Assert.Contains("Fiş eksik, lütfen ekleyin", notification.Message);
    }

    [Fact]
    public async Task SameEvent_DeliveredTwice_CreatesSingleNotification()
    {
        var created = new ExpenseCreated(Guid.NewGuid(), Guid.NewGuid(), "HR") { TenantId = Tenant };

        await HandleAsync(created);
        await HandleAsync(created);

        Assert.Single(Saved());
        _sender.Verify(s => s.SendAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExpenseApiUnavailable_StillNotifies_WithoutDetails()
    {
        _expenseApi.Status = HttpStatusCode.ServiceUnavailable;

        await HandleAsync(new ExpenseCreated(Guid.NewGuid(), Guid.NewGuid(), "HR") { TenantId = Tenant });

        var notification = Assert.Single(Saved());
        Assert.DoesNotContain("TRY", notification.Message);
    }

    [Fact]
    public async Task UserAddedToTenant_NotifiesExistingAccount_AndSendsEmail()
    {
        var globex = Guid.NewGuid();
        var globexAccount = Guid.NewGuid();

        await HandleAsync(new UserAddedToTenant(Guid.NewGuid(), "ayse@test.com", "Ayşe Yılmaz", "Acme A.Ş.",
            ["Personnel", "HR"], [new TenantAccount(globex, globexAccount)]) { TenantId = Tenant });

        var notifications = Saved();
        Assert.Equal(2, notifications.Count);
        var existing = Assert.Single(notifications, n => n.TenantId == globex);
        Assert.Equal(globexAccount, existing.RecipientUserId);
        Assert.Contains("Personel, HR rolüyle", existing.Message);
        _email.Verify(e => e.SendAsync("ayse@test.com", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class StubExpenseApi : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status)
                {
                    Content = JsonContent.Create(new ExpenseDetails(
                        Guid.NewGuid(), Guid.NewGuid(), "Travel", 1500m, "TRY", "Müşteri ziyareti için taksi", "Pending"))
                }
                : new HttpResponseMessage(Status));
    }
}
