using Microsoft.EntityFrameworkCore;
using Notifications.Api.Auth;

namespace Notifications.Api.Persistence;

public class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options, IHttpContextAccessor httpContextAccessor)
    : DbContext(options)
{
    // Expense Service ile aynı veritabanı, ayrı schema ve ayrı DB kullanıcısı.
    public const string Schema = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public DbSet<NotificationCursor> NotificationCursors => Set<NotificationCursor>();

    // Consumer'da HttpContext yoktur; consumer sadece yazar, okuma API üzerinden tenant'lı yapılır.
    private Guid? CurrentTenantId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimNames.TenantId)?.Value, out var id) ? id : null;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Notification>(b =>
        {
            b.Property(n => n.Id).ValueGeneratedNever();
            b.Property(n => n.RecipientRole).HasMaxLength(20);
            b.Property(n => n.Type).HasMaxLength(50).IsRequired();
            b.Property(n => n.Message).HasMaxLength(1000).IsRequired();
            b.HasIndex(n => new { n.TenantId, n.RecipientUserId });
            b.HasIndex(n => new { n.TenantId, n.RecipientRole });
            b.HasQueryFilter(n => n.TenantId == CurrentTenantId && !n.IsDeleted);
        });

        // Filtresiz: her zaman token'daki (tenant, kullanıcı) çiftiyle sorgulanır.
        modelBuilder.Entity<NotificationCursor>(b => b.HasKey(c => new { c.TenantId, c.UserId }));

        modelBuilder.Entity<ProcessedMessage>(b =>
        {
            b.HasKey(m => m.MessageId);
            b.Property(m => m.MessageId).ValueGeneratedNever();
        });
    }
}
