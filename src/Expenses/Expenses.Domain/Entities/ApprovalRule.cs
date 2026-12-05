using Expenses.Domain.Common;
using Expenses.Domain.Enums;

namespace Expenses.Domain.Entities;

// Tutarın TRY karşılığı eşiği AŞARSA hangi rollerin hangi sırayla onaylayacağını tanımlar.
// Örnek: 0 → [HR], 5000 → [HR, Admin]. Tenant bazında Admin tarafından yönetilir.
public class ApprovalRule : TenantEntity
{
    private ApprovalRule() { }

    public ApprovalRule(Guid tenantId, decimal thresholdTry, IEnumerable<Role> steps)
    {
        TenantId = tenantId;
        Update(thresholdTry, steps);
    }

    public decimal ThresholdTry { get; private set; }
    public List<Role> Steps { get; private set; } = [];

    public bool IsBaseRule => ThresholdTry == 0;

    public void Update(decimal thresholdTry, IEnumerable<Role> steps)
    {
        var stepList = steps.ToList();

        if (thresholdTry < 0)
            throw new DomainException("Eşik negatif olamaz.");
        if (stepList.Count == 0)
            throw new DomainException("En az bir onay adımı gerekli.");
        if (stepList.Contains(Role.Personnel))
            throw new DomainException("Personel rolü onay adımı olamaz.");

        ThresholdTry = thresholdTry;
        Steps = stepList;
    }

    // Tutarın aştığı en yüksek eşikli kural seçilir: 5.000 → 0 kuralı, 5.000,01 → 5.000 kuralı.
    public static ApprovalRule? Match(IEnumerable<ApprovalRule> rules, decimal amountTry)
        => rules.Where(r => amountTry > r.ThresholdTry).MaxBy(r => r.ThresholdTry);
}
