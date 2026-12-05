using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Expenses.Infrastructure.Persistence.Configurations;

public class ExpenseApprovalHistoryConfiguration : IEntityTypeConfiguration<ExpenseApprovalHistory>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalHistory> builder)
    {
        builder.Property(a => a.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Decision).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Reason).HasMaxLength(1000);
    }
}
