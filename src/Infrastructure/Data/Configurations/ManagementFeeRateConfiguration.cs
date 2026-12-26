using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund charges §6: the dated management fee rates of a managed fund (script 0108).</summary>
public class ManagementFeeRateConfiguration : IEntityTypeConfiguration<ManagementFeeRate>
{
    public void Configure(EntityTypeBuilder<ManagementFeeRate> builder)
    {
        builder.ToTable("ManagementFeeRates");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.EffectiveFrom).HasColumnType("date").IsRequired();
        builder.Property(row => row.RatePercent).HasColumnType("decimal(7,4)").IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.EffectiveFrom }).IsUnique();
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
