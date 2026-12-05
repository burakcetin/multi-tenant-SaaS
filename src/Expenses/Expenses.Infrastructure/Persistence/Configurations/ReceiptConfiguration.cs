using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Expenses.Infrastructure.Persistence.Configurations;

public class ReceiptConfiguration : IEntityTypeConfiguration<Receipt>
{
    public void Configure(EntityTypeBuilder<Receipt> builder)
    {
        builder.Property(r => r.FileName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(r => r.Content).IsRequired();
        builder.Property(r => r.TotalAmount).HasPrecision(18, 2);
        builder.Property(r => r.Serial).HasMaxLength(10);
        builder.Property(r => r.Number).HasMaxLength(20);
        builder.Property(r => r.TaxNo).HasMaxLength(11);
        builder.Property(r => r.DuplicateKey).HasMaxLength(100);

        builder.HasIndex(r => new { r.TenantId, r.DuplicateKey });
    }
}
