using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund units §6: the pricing settings of a managed fund with a unit (script 0106).</summary>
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
        // Fund-dealing R4: their columns come with the script of that slice.
        builder.Ignore(row => row.CutOffTime);
        builder.Ignore(row => row.MinimumApplicationAmount);
        builder.Ignore(row => row.MinimumHoldingUnits);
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
