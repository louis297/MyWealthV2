using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund valuation §6: one fund valuation per managed fund and UTC day (script 0105).</summary>
public class FundValuationConfiguration : IEntityTypeConfiguration<FundValuation>
{
    public void Configure(EntityTypeBuilder<FundValuation> builder)
    {
        builder.ToTable("FundValuations");
        builder.HasKey(valuation => valuation.Id);
        builder.Property(valuation => valuation.Id).ValueGeneratedOnAdd();
        builder.Property(valuation => valuation.Date).HasColumnName("ValuationDate").HasColumnType("date").IsRequired();
        builder.Property(valuation => valuation.BaseCurrency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(valuation => valuation.Assets).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(valuation => valuation.Liabilities).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(valuation => valuation.NetAssetValue).HasColumnType("decimal(18,4)").IsRequired();
        builder.HasIndex(valuation => new { valuation.ManagedFundId, valuation.Date }).IsUnique();
        builder.HasIndex(valuation => new { valuation.TenantId, valuation.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(valuation => valuation.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(valuation => valuation.ValuationRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(valuation => valuation.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(valuation => valuation.BaseCurrency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(valuation => valuation.Lines)
            .WithOne()
            .HasForeignKey(line => line.FundValuationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FundValuationLines_FundValuations_TenantId_FundValuationId");
        builder.Navigation(valuation => valuation.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund valuation §6: the lines of a fund valuation (scripts 0105, 0107, 0108, 0109, 0111).</summary>
public class FundValuationLineConfiguration : IEntityTypeConfiguration<FundValuationLine>
{
    public void Configure(EntityTypeBuilder<FundValuationLine> builder)
    {
        builder.ToTable("FundValuationLines");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedOnAdd();
        builder.Property(line => line.Currency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(line => line.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(line => line.FxRate).HasColumnType("decimal(18,8)");
        builder.Property(line => line.FxDate).HasColumnType("date");
        builder.Property(line => line.FxSource).HasMaxLength(50);
        builder.Property(line => line.Value).HasColumnType("decimal(18,4)");
        builder.HasIndex(line => new { line.FundValuationId, line.StoredValuationId })
            .IsUnique()
            .HasFilter("[StoredValuationId] IS NOT NULL");
        builder.HasIndex(line => new { line.FundValuationId, line.CorporateActionEntitlementId })
            .IsUnique()
            .HasFilter("[CorporateActionEntitlementId] IS NOT NULL");
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(line => line.AccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoredValuation>()
            .WithMany()
            .HasForeignKey(line => line.StoredValuationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => new { line.FundValuationId, line.DealingSettlementId })
            .IsUnique()
            .HasFilter("[DealingSettlementId] IS NOT NULL");
        builder.HasOne<DealingSettlement>()
            .WithMany()
            .HasForeignKey(line => line.DealingSettlementId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => new { line.FundValuationId, line.FundExpenseId })
            .IsUnique()
            .HasFilter("[FundExpenseId] IS NOT NULL");
        builder.HasOne<FundExpense>()
            .WithMany()
            .HasForeignKey(line => line.FundExpenseId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => new { line.FundValuationId, line.PricingErrorId })
            .IsUnique()
            .HasFilter("[PricingErrorId] IS NOT NULL");
        builder.HasOne<PricingError>()
            .WithMany()
            .HasForeignKey(line => line.PricingErrorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => new { line.FundValuationId, line.FundTaxQuarterId })
            .IsUnique()
            .HasFilter("[FundTaxQuarterId] IS NOT NULL");
        builder.HasOne<FundTaxQuarter>()
            .WithMany()
            .HasForeignKey(line => line.FundTaxQuarterId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CorporateActionEntitlement>()
            .WithMany()
            .HasForeignKey(line => line.CorporateActionEntitlementId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(line => line.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(line => line.Currency)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
