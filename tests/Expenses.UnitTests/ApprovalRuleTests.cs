using Expenses.Domain.Common;
using Expenses.Domain.Entities;
using Expenses.Domain.Enums;

namespace Expenses.UnitTests;

public class ApprovalRuleTests
{
    private static readonly Guid Tenant = Guid.NewGuid();

    private static readonly ApprovalRule[] SeedRules =
    [
        new(Tenant, 0m, [Role.HR]),
        new(Tenant, 5000m, [Role.HR, Role.Admin])
    ];

    [Theory]
    [InlineData(0.01, 0)]
    [InlineData(5000, 0)]
    [InlineData(5000.01, 5000)]
    [InlineData(250000, 5000)]
    public void Match_PicksHighestThresholdBelowAmount(decimal amountTry, decimal expectedThreshold)
        => Assert.Equal(expectedThreshold, ApprovalRule.Match(SeedRules, amountTry)!.ThresholdTry);

    [Fact]
    public void Match_WithoutRules_ReturnsNull()
        => Assert.Null(ApprovalRule.Match([], 100m));

    [Fact]
    public void PersonnelStep_IsNotAllowed()
        => Assert.Throws<DomainException>(() => new ApprovalRule(Tenant, 0m, [Role.Personnel]));

    [Fact]
    public void NegativeThreshold_IsNotAllowed()
        => Assert.Throws<DomainException>(() => new ApprovalRule(Tenant, -1m, [Role.HR]));
}
