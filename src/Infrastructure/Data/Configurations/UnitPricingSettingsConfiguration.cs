using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund units §6: the pricing settings of a managed fund with a unit (scripts 0106, 0107, 0109).</summary>
public class UnitPricingSettingsConfiguration : IEntityTypeConfiguration<UnitPricingSettings>
{
    public void Configure(EntityTypeBuilder<UnitPricingSettings> builder)
    {
        builder.ToTable("UnitPricingSettings");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.EffectiveFrom).HasColumnType("date");
        // A bit per weekday, Monday = 1 to Sunday = 64.
        builder.Property(row => row.PricingWeekdays)
            .HasConversion(weekdays => weekdays.Mask, mask => PricingWeekdays.FromMask(mask))
            .IsRequired();
        builder.Property(row => row.PriceMoveLimitPercent).HasColumnType("decimal(5,2)").IsRequired();
        // Fund-dealing R4 (script 0107).
        builder.Property(row => row.CutOffTime).HasColumnType("time(0)").IsRequired();
        builder.Property(row => row.MinimumApplicationAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.MinimumHoldingUnits).HasColumnType("decimal(18,8)").IsRequired();
        // Fund-pricing-errors R4 (script 0109).
        builder.Property(row => row.PricingErrorThresholdPercent).HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(row => row.MinimumCompensationAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.EffectiveFrom })
            .IsUnique()
            .HasFilter("[EffectiveFrom] IS NOT NULL");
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
