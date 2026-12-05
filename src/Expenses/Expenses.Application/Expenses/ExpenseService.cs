using Contracts.Events;
using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Receipts;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;
using FluentValidation;

namespace Expenses.Application.Expenses;

public class ExpenseService(
    IExpenseRepository expenses,
    IReceiptRepository receipts,
    IUserRepository users,
    IApprovalRuleRepository approvalRules,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    ICurrentUser currentUser,
    IExchangeRateProvider exchangeRates,
    IValidator<ExpenseRequest> requestValidator,
    IValidator<ExpenseQuery> queryValidator)
{
    private Guid CurrentUserId => currentUser.UserId ?? throw new ForbiddenException("Kullanıcı çözümlenemedi.");

    private bool CanSeeAll => currentUser.IsInRole(Role.HR) || currentUser.IsInRole(Role.Admin);

    public async Task<PagedResult<ExpenseResponse>> ListAsync(ExpenseQuery query, CancellationToken ct = default)
    {
        await queryValidator.ValidateAndThrowAsync(query, ct);

        var result = await expenses.ListAsync(query, CanSeeAll ? null : CurrentUserId, query.ApprovedByMe ? CurrentUserId : null, ct);
        var names = await users.GetNamesAsync(result.Items.Select(e => e.EmployeeId), ct);

        return result.Map(e => ExpenseResponse.From(e, names.GetValueOrDefault(e.EmployeeId)));
    }

    public async Task<ExpenseDetailResponse> GetAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await expenses.GetWithApprovalsAsync(id, ct);

        // Başkasının talebi için 403 yerine 404: kaydın varlığı da ifşa edilmez.
        if (expense is null || (!CanSeeAll && expense.EmployeeId != CurrentUserId))
            throw new NotFoundException("Harcama talebi bulunamadı.");

        return ExpenseDetailResponse.From(expense);
    }

    // Servisler arası çağrı: tenant filter geçerli, kullanıcı bazlı görünürlük kontrolü yok.
    public async Task<ExpenseResponse> GetForInternalAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await expenses.GetByIdAsync(id, ct) ?? throw new NotFoundException("Harcama talebi bulunamadı.");
        return ExpenseResponse.From(expense);
    }

    public async Task<ExpenseResponse> CreateAsync(ExpenseRequest request, CancellationToken ct = default)
    {
        await requestValidator.ValidateAndThrowAsync(request, ct);

        var expense = new Expense(CurrentUserId, request.Category!.Value, request.Amount, request.Currency!.Value, request.Description);
        await AttachReceiptAsync(expense, request.ReceiptId, ct);

        expenses.Add(expense);
        await unitOfWork.SaveChangesAsync(ct);

        return ExpenseResponse.From(expense);
    }

    public async Task<ExpenseResponse> UpdateAsync(Guid id, ExpenseRequest request, CancellationToken ct = default)
    {
        await requestValidator.ValidateAndThrowAsync(request, ct);

        var expense = await GetOwnAsync(id, ct);
        expense.Update(request.Category!.Value, request.Amount, request.Currency!.Value, request.Description);
        await AttachReceiptAsync(expense, request.ReceiptId, ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ExpenseResponse.From(expense);
    }

    // Fişi talebi görebilen herkes (sahibi, HR, Admin) görebilir.
    public async Task<ReceiptFile> GetReceiptAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await expenses.GetByIdAsync(id, ct);
        if (expense is null || (!CanSeeAll && expense.EmployeeId != CurrentUserId))
            throw new NotFoundException("Harcama talebi bulunamadı.");

        var receipt = expense.ReceiptId is { } receiptId ? await receipts.GetByIdAsync(receiptId, ct) : null;
        return receipt is null
            ? throw new NotFoundException("Talebe eklenmiş fiş yok.")
            : new ReceiptFile(receipt.Content, receipt.ContentType, receipt.FileName);
    }

    public async Task<ExpenseResponse> SubmitAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await GetOwnAsync(id, ct);

        // Kur TCMB'den alınır; kural tutarın TRY karşılığına göre seçilir. Kur ve adımlar talebe kopyalanır.
        var rate = await exchangeRates.GetTryRateAsync(expense.Currency, ct);
        var rule = ApprovalRule.Match(await approvalRules.ListAsync(ct), expense.ToTry(rate.Rate))
                   ?? throw new BusinessRuleException("Bu tutar için tanımlı bir onay kuralı yok.");

        expense.Submit(rate.Rate, rate.Date, rule.Steps, DateTime.UtcNow);

        // ExpenseCreated taslakta değil, onaya gönderildiğinde yayınlanır; ilk adımın rolüne bildirim gider.
        outbox.Add(new ExpenseCreated(expense.Id, expense.EmployeeId, expense.CurrentApproverRole!.Value.ToString())
        {
            TenantId = expense.TenantId
        });

        await unitOfWork.SaveChangesAsync(ct);
        return ExpenseResponse.From(expense);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await GetOwnAsync(id, ct);
        expense.EnsureDeletable();

        expenses.Remove(expense);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<ExpenseDetailResponse> ApproveAsync(Guid id, CancellationToken ct = default)
    {
        var expense = await GetForApprovalAsync(id, ct);
        expense.Approve(CurrentUserId, currentUser.Roles, DateTime.UtcNow);

        // Son adımda talep sahibine "onaylandı", ara adımda sıradaki onaycıya "onayınızı bekliyor".
        if (expense.Status == ExpenseStatus.Approved)
            outbox.Add(new ExpenseApproved(expense.Id, expense.EmployeeId, CurrentUserId) { TenantId = expense.TenantId });
        else
            outbox.Add(new ExpenseStepApproved(expense.Id, expense.EmployeeId, CurrentUserId, expense.CurrentApproverRole!.Value.ToString())
            {
                TenantId = expense.TenantId
            });

        await unitOfWork.SaveChangesAsync(ct);
        return ExpenseDetailResponse.From(expense);
    }

    public async Task<ExpenseDetailResponse> RejectAsync(Guid id, RejectExpenseRequest request, CancellationToken ct = default)
    {
        var expense = await GetForApprovalAsync(id, ct);
        expense.Reject(CurrentUserId, currentUser.Roles, request.Reason, DateTime.UtcNow);

        outbox.Add(new ExpenseRejected(expense.Id, expense.EmployeeId, CurrentUserId, expense.RejectionReason!)
        {
            TenantId = expense.TenantId
        });

        await unitOfWork.SaveChangesAsync(ct);
        return ExpenseDetailResponse.From(expense);
    }

    // Fiş yükleyen kişiye ait olmalı ve başka bir talepte kullanılmamalı.
    // Aynı fiş (Seri+Sıra / VKN+tarih+fiş no) başka bir talepte varsa engellenmez, onaycıya uyarı olarak gösterilir.
    private async Task AttachReceiptAsync(Expense expense, Guid? receiptId, CancellationToken ct)
    {
        if (receiptId == expense.ReceiptId)
            return;

        Guid? duplicateOf = null;
        if (receiptId is { } id)
        {
            var receipt = await receipts.GetByIdAsync(id, ct);
            if (receipt is null || receipt.UploadedBy != CurrentUserId)
                throw new NotFoundException("Fiş bulunamadı.");

            if (await receipts.IsAttachedAsync(id, expense.Id, ct))
                throw new BusinessRuleException("Bu fiş başka bir talebe eklenmiş.");

            if (receipt.DuplicateKey is { } key)
                duplicateOf = await receipts.FindExpenseByDuplicateKeyAsync(key, expense.Id, ct);
        }

        expense.AttachReceipt(receiptId, duplicateOf);
    }

    private async Task<Expense> GetOwnAsync(Guid id, CancellationToken ct)
    {
        var expense = await expenses.GetByIdAsync(id, ct);

        if (expense is null || expense.EmployeeId != CurrentUserId)
            throw new NotFoundException("Harcama talebi bulunamadı.");

        return expense;
    }

    private async Task<Expense> GetForApprovalAsync(Guid id, CancellationToken ct)
        => await expenses.GetWithApprovalsAsync(id, ct) ?? throw new NotFoundException("Harcama talebi bulunamadı.");
}
