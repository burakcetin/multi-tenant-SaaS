using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notifications.Api.Auth;
using Notifications.Api.Persistence;

namespace Notifications.Api.Controllers;

public record TenantUnreadCount(Guid TenantId, int Unread);

[ApiController]
[Route("api/notifications")]
public class NotificationsController(NotificationsDbContext db) : ControllerBase
{
    private const int MaxResults = 50;

    private Guid TenantId => Guid.Parse(User.FindFirstValue(ClaimNames.TenantId)!);
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimNames.UserId)!);

    // Sadece token'daki aktif tenant: kullanıcıya özel + rolüne gönderilmiş bildirimler. Tenant filtresi DbContext'te.
    [HttpGet]
    public async Task<List<NotificationResponse>> List(CancellationToken ct)
    {
        var userId = UserId;
        var roles = User.FindAll(ClaimNames.Role).Select(c => c.Value).ToList();

        return await db.Notifications
            .Where(n => n.RecipientUserId == userId || (n.RecipientRole != null && roles.Contains(n.RecipientRole)))
            .OrderByDescending(n => n.CreatedAt)
            .Take(MaxResults)
            .Select(n => NotificationResponse.From(n))
            .ToListAsync(ct);
    }

    // Aktif tenant'taki bildirimler görüldü; okunmamış sayısı sıfırlanır.
    [HttpPost("seen")]
    public async Task<IActionResult> MarkSeen(CancellationToken ct)
    {
        var cursor = await db.NotificationCursors.FindAsync([TenantId, UserId], ct);
        if (cursor is null)
            db.NotificationCursors.Add(new NotificationCursor(TenantId, UserId, DateTime.UtcNow));
        else
            cursor.MarkSeen(DateTime.UtcNow);

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // Şirket seçicideki sayılar. Sadece kullanıcının kendi hesapları (token'daki imzalı membership'ler) için
    // ve sadece sayı döner; başka tenant'ın bildirim içeriği bu servisten hiçbir zaman çıkmaz.
    [HttpGet("unread-counts")]
    public async Task<List<TenantUnreadCount>> UnreadCounts(CancellationToken ct)
    {
        var result = new List<TenantUnreadCount>();

        foreach (var membership in Membership.FromClaims(User))
        {
            var lastSeen = await db.NotificationCursors
                .Where(c => c.TenantId == membership.TenantId && c.UserId == membership.UserId)
                .Select(c => (DateTime?)c.LastSeenAt)
                .FirstOrDefaultAsync(ct) ?? DateTime.UnixEpoch;

            var roles = membership.Roles.ToList();
            var unread = await db.Notifications
                .IgnoreQueryFilters()
                .Where(n => n.TenantId == membership.TenantId && !n.IsDeleted && n.CreatedAt > lastSeen)
                .Where(n => n.RecipientUserId == membership.UserId || (n.RecipientRole != null && roles.Contains(n.RecipientRole)))
                .CountAsync(ct);

            result.Add(new TenantUnreadCount(membership.TenantId, unread));
        }

        return result;
    }
}
