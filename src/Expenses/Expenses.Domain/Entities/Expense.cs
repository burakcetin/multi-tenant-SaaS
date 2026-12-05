using Expenses.Domain.Common;
using Expenses.Domain.Enums;

namespace Expenses.Domain.Entities;

public class Expense : TenantEntity
{
    public const int MinRejectionReasonLength = 10;

    private readonly List<ExpenseApprovalHistory> _approvals = [];

    private Expense() { }

    public Expense(Guid employeeId, ExpenseCategory category, decimal amount, Currency currency, string description)
    {
        EmployeeId = employeeId;
        Status = ExpenseStatus.Draft;
        SetDetails(category, amount, currency, description);
    }

    public Guid EmployeeId { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public decimal Amount { get; private set; }
    public Currency Currency { get; private set; }
    public string Description { get; private set; } = null!;
    public ExpenseStatus Status { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTime? SubmittedAt { get; private set; }

    // Gönderim anındaki kur, TRY karşılığı ve onay adımları: kural veya kur sonradan değişse de bu talep etkilenmez.
    public decimal? ExchangeRate { get; private set; }
    public DateOnly? ExchangeRateDate { get; private set; }
    public decimal? AmountInTry { get; private set; }
    public List<Role> ApprovalSteps { get; private set; } = [];
    public int CurrentStep { get; private set; }

    // Fiş opsiyonel. DuplicateReceiptExpenseId: aynı fişin daha önce kullanıldığı talep; onaycıya uyarı olarak gösterilir.
    public Guid? ReceiptId { get; private set; }
    public Guid? DuplicateReceiptExpenseId { get; private set; }

    // PostgreSQL xmin ile optimistic concurrency.
    public uint Version { get; private set; }

    public IReadOnlyCollection<ExpenseApprovalHistory> Approvals => _approvals;

    public Role? CurrentApproverRole => Status == ExpenseStatus.Pending ? ApprovalSteps[CurrentStep] : null;

    public void Update(ExpenseCategory category, decimal amount, Currency currency, string description)
    {
        EnsureDraft("Sadece taslak talepler güncellenebilir.");
        SetDetails(category, amount, currency, description);
    }

    public void AttachReceipt(Guid? receiptId, Guid? duplicateOfExpenseId)
    {
        EnsureDraft("Sadece taslak taleplerin fişi değiştirilebilir.");
        ReceiptId = receiptId;
        DuplicateReceiptExpenseId = receiptId is null ? null : duplicateOfExpenseId;
    }

    public decimal ToTry(decimal exchangeRate) => Math.Round(Amount * exchangeRate, 2, MidpointRounding.AwayFromZero);

    public void Submit(decimal exchangeRate, DateOnly exchangeRateDate, IReadOnlyList<Role> approvalSteps, DateTime now)
    {
        EnsureDraft("Sadece taslak talepler gönderilebilir.");

        if (approvalSteps.Count == 0)
            throw new DomainException("Onay adımı tanımlı değil.");

        if (exchangeRate <= 0)
            throw new DomainException("Kur sıfırdan büyük olmalıdır.");

        ExchangeRate = exchangeRate;
        ExchangeRateDate = exchangeRateDate;
        AmountInTry = ToTry(exchangeRate);
        ApprovalSteps = approvalSteps.ToList();
        CurrentStep = 0;
        Status = ExpenseStatus.Pending;
        SubmittedAt = now;
    }

    public void EnsureDeletable() => EnsureDraft("Sadece taslak talepler silinebilir.");

    public void Approve(Guid approverId, IReadOnlyCollection<Role> approverRoles, DateTime now)
    {
        var role = EnsureCanDecide(approverId, approverRoles);
        AddApproval(approverId, role, ApprovalDecision.Approved, null, now);

        CurrentStep++;
        if (CurrentStep == ApprovalSteps.Count)
            Status = ExpenseStatus.Approved;
    }

    public void Reject(Guid approverId, IReadOnlyCollection<Role> approverRoles, string reason, DateTime now)
    {
        reason = reason?.Trim() ?? "";
        if (reason.Length < MinRejectionReasonLength)
            throw new DomainException($"Red nedeni en az {MinRejectionReasonLength} karakter olmalıdır.");

        var role = EnsureCanDecide(approverId, approverRoles);
        AddApproval(approverId, role, ApprovalDecision.Rejected, reason, now);

        Status = ExpenseStatus.Rejected;
        RejectionReason = reason;
    }

    private Role EnsureCanDecide(Guid approverId, IReadOnlyCollection<Role> approverRoles)
    {
        if (Status != ExpenseStatus.Pending)
            throw new DomainException("Talep onay beklemiyor.");

        if (approverId == EmployeeId)
            throw new DomainException("Kendi talebiniz üzerinde onay işlemi yapamazsınız.");

        var requiredRole = ApprovalSteps[CurrentStep];
        if (!approverRoles.Contains(requiredRole))
            throw new DomainException($"Talep {requiredRole} onayı bekliyor.");

        // Her adımı farklı bir kişi onaylar; çok adımlı onay tek kişiyle geçilemez.
        if (_approvals.Any(a => a.ApproverId == approverId))
            throw new DomainException("Önceki bir adımı onaylayan kişi bu talepte tekrar işlem yapamaz.");

        return requiredRole;
    }

    private void AddApproval(Guid approverId, Role role, ApprovalDecision decision, string? reason, DateTime now)
        => _approvals.Add(new ExpenseApprovalHistory(TenantId, Id, approverId, CurrentStep + 1, role, decision, reason, now));

    private void SetDetails(ExpenseCategory category, decimal amount, Currency currency, string description)
    {
        if (amount <= 0)
            throw new DomainException("Tutar sıfırdan büyük olmalıdır.");

        Category = category;
        Amount = amount;
        Currency = currency;
        Description = description.Trim();
    }

    private void EnsureDraft(string message)
    {
        if (Status != ExpenseStatus.Draft)
            throw new DomainException(message);
    }
}
