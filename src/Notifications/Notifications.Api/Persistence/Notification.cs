namespace Notifications.Api.Persistence;

// Alıcı ya belirli bir kullanıcıdır (talep sahibi) ya da tenant içindeki bir roldür (HR).
public class Notification
{
    private Notification() { }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid TenantId { get; private set; }
    // Harcamayla ilgisi olmayan bildirimlerde (ör. şirkete eklenme) boş.
    public Guid? ExpenseId { get; private set; }
    public Guid? RecipientUserId { get; private set; }
    public string? RecipientRole { get; private set; }
    public string Type { get; private set; } = null!;
    public string Message { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    public static Notification ForUser(Guid tenantId, Guid? expenseId, Guid userId, string type, string message)
        => Create(tenantId, expenseId, type, message, userId, null);

    public static Notification ForRole(Guid tenantId, Guid? expenseId, string role, string type, string message)
        => Create(tenantId, expenseId, type, message, null, role);

    private static Notification Create(Guid tenantId, Guid? expenseId, string type, string message, Guid? userId, string? role) => new()
    {
        TenantId = tenantId,
        ExpenseId = expenseId,
        RecipientUserId = userId,
        RecipientRole = role,
        Type = type,
        Message = message,
        CreatedAt = DateTime.UtcNow
    };
}
