using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Expenses.Infrastructure.Persistence.Configurations;

public class ApprovalRuleConfiguration : IEntityTypeConfiguration<ApprovalRule>
{
    public void Configure(EntityTypeBuilder<ApprovalRule> builder)
    {
        builder.Property(r => r.ThresholdTry).HasPrecision(18, 2);
        builder.Ignore(r => r.IsBaseRule);

        builder.HasIndex(r => new { r.TenantId, r.ThresholdTry })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}
