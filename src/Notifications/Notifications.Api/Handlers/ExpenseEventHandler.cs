using System.Text.Json;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Notifications.Api.Clients;
using Notifications.Api.Persistence;
using Notifications.Api.Sending;

namespace Notifications.Api.Handlers;

public class ExpenseEventHandler(
    NotificationsDbContext db,
    ExpenseApiClient expenseApi,
    INotificationSender sender,
    IEmailSender emailSender,
    ILogger<ExpenseEventHandler> logger)
{
    public async Task HandleAsync(string routingKey, string payload, CancellationToken ct)
    {
        IntegrationEvent integrationEvent = routingKey switch
        {
            ExpenseEventRouting.Created => Deserialize<ExpenseCreated>(payload),
            ExpenseEventRouting.StepApproved => Deserialize<ExpenseStepApproved>(payload),
            ExpenseEventRouting.Approved => Deserialize<ExpenseApproved>(payload),
            ExpenseEventRouting.Rejected => Deserialize<ExpenseRejected>(payload),
            ExpenseEventRouting.UserAdded => Deserialize<UserAddedToTenant>(payload),
            ExpenseEventRouting.UserRolesChanged => Deserialize<UserRolesChanged>(payload),
            _ => throw new InvalidOperationException($"Bilinmeyen routing key: {routingKey}")
        };

        if (await db.ProcessedMessages.AnyAsync(m => m.MessageId == integrationEvent.EventId, ct))
        {
            logger.LogInformation("Mesaj daha önce işlenmiş, atlanıyor: {EventId}", integrationEvent.EventId);
            return;
        }

        List<Notification> notifications = integrationEvent is UserAddedToTenant added
            ? CreateUserAddedNotifications(added)
            : [await CreateNotificationAsync(integrationEvent, ct)];

        // Bildirimler ve işlendi kaydı aynı transaction'da yazılır.
        db.Notifications.AddRange(notifications);
        db.ProcessedMessages.Add(new ProcessedMessage(integrationEvent.EventId, DateTime.UtcNow));
        await db.SaveChangesAsync(ct);

        foreach (var notification in notifications)
            await sender.SendAsync(notification, ct);

        // Email sadece kişinin başka bir şirkette zaten hesabı varsa: "yeni bir şirkete eklendiniz".
        if (integrationEvent is UserAddedToTenant { ExistingAccounts.Count: > 0 } user)
        {
            await emailSender.SendAsync(
                user.Email,
                $"{user.TenantName} şirketine eklendiniz",
                $"Merhaba {user.FullName}, {user.TenantName} şirketine {DescribeRoles(user.Roles)} rolüyle eklendiniz. Mevcut şifrenizle tekrar giriş yaptığınızda şirket seçiciden geçiş yapabilirsiniz.",
                ct);
        }
    }

    // Kişinin diğer şirketlerdeki hesaplarına (açık ekranları varsa anında) ve yeni hesabına birer bildirim.
    private static List<Notification> CreateUserAddedNotifications(UserAddedToTenant e)
    {
        var message = $"{e.TenantName} şirketine {DescribeRoles(e.Roles)} rolüyle eklendiniz.";

        return e.ExistingAccounts
            .Select(a => Notification.ForUser(a.TenantId, null, a.UserId, nameof(UserAddedToTenant),
                $"{message} Görmek için çıkış yapıp tekrar giriş yapın."))
            .Append(Notification.ForUser(e.TenantId, null, e.UserId, nameof(UserAddedToTenant), $"{message} Hoş geldiniz."))
            .ToList();
    }

    private async Task<Notification> CreateNotificationAsync(IntegrationEvent integrationEvent, CancellationToken ct)
    {
        switch (integrationEvent)
        {
            case ExpenseCreated e:
            {
                var details = await expenseApi.GetAsync(e.TenantId, e.ExpenseId, ct);
                return Notification.ForRole(e.TenantId, e.ExpenseId, e.ApproverRole, nameof(ExpenseCreated),
                    $"Onay bekleyen yeni harcama talebi{Describe(details)}.");
            }
            case ExpenseStepApproved e:
            {
                var details = await expenseApi.GetAsync(e.TenantId, e.ExpenseId, ct);
                return Notification.ForRole(e.TenantId, e.ExpenseId, e.NextApproverRole, nameof(ExpenseStepApproved),
                    $"Önceki adım onaylandı, onayınızı bekleyen harcama talebi{Describe(details)}.");
            }
            case ExpenseApproved e:
            {
                var details = await expenseApi.GetAsync(e.TenantId, e.ExpenseId, ct);
                return Notification.ForUser(e.TenantId, e.ExpenseId, e.EmployeeId, nameof(ExpenseApproved),
                    $"Harcama talebiniz onaylandı{Describe(details)}.");
            }
            case ExpenseRejected e:
            {
                var details = await expenseApi.GetAsync(e.TenantId, e.ExpenseId, ct);
                return Notification.ForUser(e.TenantId, e.ExpenseId, e.EmployeeId, nameof(ExpenseRejected),
                    $"Harcama talebiniz reddedildi{Describe(details)}. Neden: {e.Reason}");
            }
            case UserRolesChanged e:
                return Notification.ForUser(e.TenantId, null, e.UserId, nameof(UserRolesChanged),
                    $"{e.TenantName} şirketindeki rolleriniz güncellendi: {DescribeRoles(e.Roles)}. Geçerli olması için çıkış yapıp tekrar giriş yapın.");
            default:
                throw new InvalidOperationException($"Desteklenmeyen event: {integrationEvent.GetType().Name}");
        }
    }

    private static string DescribeRoles(IEnumerable<string> roles)
        => string.Join(", ", roles.Select(r => r == "Personnel" ? "Personel" : r));

    private static string Describe(ExpenseDetails? details)
        => details is null ? "" : $" ({details.Amount:N2} {details.Currency}, {details.Category})";

    private static T Deserialize<T>(string payload)
        => JsonSerializer.Deserialize<T>(payload, JsonSerializerOptions.Web)
           ?? throw new InvalidOperationException("Boş mesaj.");
}
