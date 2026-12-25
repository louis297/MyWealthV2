using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund units §6: one unit price per managed fund and pricing day (script 0106).</summary>
public class UnitPriceConfiguration : IEntityTypeConfiguration<UnitPrice>
{
    public void Configure(EntityTypeBuilder<UnitPrice> builder)
    {
        builder.ToTable("UnitPrices");
        builder.Property(price => price.PublicId).IsRequired();
        builder.Property(price => price.Date).HasColumnName("PriceDate").HasColumnType("date").IsRequired();
        builder.Property(price => price.UnitsOnIssue).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(price => price.NetAssetValue).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(price => price.WorkedOutPrice).HasColumnType("decimal(18,8)");
        builder.Property(price => price.PreviousPrice).HasColumnType("decimal(18,8)");
        builder.Property(price => price.PreviousPriceDate).HasColumnType("date");
        builder.Property(price => price.Price).HasColumnType("decimal(18,8)");
        builder.Property(price => price.StatedNetAssetValue).HasColumnType("decimal(18,4)");
        builder.Property(price => price.StatedPrice).HasColumnType("decimal(18,8)");
        builder.Property(price => price.StatedReason).HasMaxLength(UnitPrice.ReasonMaxLength);
        builder.Property(price => price.DecisionReason).HasMaxLength(UnitPrice.ReasonMaxLength);
        builder.Property(price => price.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(price => price.RowVersion).IsRowVersion();
        builder.HasIndex(price => price.PublicId).IsUnique();
        builder.HasIndex(price => new { price.ManagedFundId, price.Date }).IsUnique();
        builder.HasIndex(price => new { price.TenantId, price.Status });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(price => price.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundValuation>()
            .WithMany()
            .HasForeignKey(price => price.FundValuationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitPricingSettings>()
            .WithMany()
            .HasForeignKey(price => price.UnitPricingSettingsId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(price => price.ValuationRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(price => price.StatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(price => price.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(price => price.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
