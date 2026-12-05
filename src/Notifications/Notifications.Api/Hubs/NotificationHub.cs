using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Notifications.Api.Auth;

namespace Notifications.Api.Hubs;

// Bağlantı, tenant'a özel kullanıcı ve rol gruplarına eklenir; böylece bir tenant'ın bildirimi başka tenant'a gitmez.
// HR/Admin rol bildirimlerini, herkes (personel dahil) kendine özel bildirimleri alır.
[Authorize]
public class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string NotificationMethod = "notification";

    public static string UserGroup(Guid tenantId, Guid userId) => $"tenant:{tenantId}:user:{userId}";
    public static string RoleGroup(Guid tenantId, string role) => $"tenant:{tenantId}:role:{role}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User!;
        var tenantId = Guid.Parse(user.FindFirst(ClaimNames.TenantId)!.Value);
        var userId = Guid.Parse(user.FindFirst(ClaimNames.UserId)!.Value);

        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(tenantId, userId));
        foreach (var role in user.FindAll(ClaimNames.Role).Select(c => c.Value))
            await Groups.AddToGroupAsync(Context.ConnectionId, RoleGroup(tenantId, role));

        await base.OnConnectedAsync();
    }
}
