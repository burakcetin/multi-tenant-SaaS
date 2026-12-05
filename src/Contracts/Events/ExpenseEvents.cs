namespace Contracts.Events;

// Event'ler bilerek ince tutuldu; Notification Service detay için Expense Service'e HTTP ile sorar.
// ApproverRole: ilk onay adımının rolü; bildirim bu role gider.
public record ExpenseCreated(Guid ExpenseId, Guid EmployeeId, string ApproverRole) : IntegrationEvent;

// Ara adım onaylandı; talep sıradaki rolün onayını bekliyor.
public record ExpenseStepApproved(Guid ExpenseId, Guid EmployeeId, Guid ApprovedBy, string NextApproverRole) : IntegrationEvent;

public record ExpenseApproved(Guid ExpenseId, Guid EmployeeId, Guid ApprovedBy) : IntegrationEvent;

public record ExpenseRejected(Guid ExpenseId, Guid EmployeeId, Guid RejectedBy, string Reason) : IntegrationEvent;
