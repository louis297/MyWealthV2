using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund income §6: the tax settings of a managed fund (script 0110), with the IRD number of the fund (script 0112) and its last
/// PIE day (script 0114).</summary>
public class FundTaxSettingsConfiguration : IEntityTypeConfiguration<FundTaxSettings>
{
    public void Configure(EntityTypeBuilder<FundTaxSettings> builder)
    {
        builder.ToTable("FundTaxSettings");
        builder.Property(settings => settings.PublicId).IsRequired();
        builder.Property(settings => settings.MultiRatePieFrom).HasColumnType("date").IsRequired();
        builder.Property(settings => settings.IrdNumber).HasIrdNumberColumn();
        builder.Property(settings => settings.MultiRatePieTo).HasColumnType("date");
        builder.Property(settings => settings.LastDayStatedByName).HasMaxLength(200);
        builder.Property(settings => settings.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(settings => settings.RowVersion).IsRowVersion();
        builder.HasIndex(settings => settings.PublicId).IsUnique();
        builder.HasIndex(settings => settings.ManagedFundId).IsUnique();
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(settings => settings.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(settings => settings.StatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(settings => settings.LastDayStatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(settings => settings.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund income §6: one fund income per managed fund and UTC day (script 0110).</summary>
public class FundIncomeConfiguration : IEntityTypeConfiguration<FundIncome>
{
    public void Configure(EntityTypeBuilder<FundIncome> builder)
    {
        builder.ToTable("FundIncomes");
        builder.HasKey(income => income.Id);
        builder.Property(income => income.Id).ValueGeneratedOnAdd();
        builder.Property(income => income.Date).HasColumnName("IncomeDate").HasColumnType("date").IsRequired();
        builder.Property(income => income.AssessableIncome).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(income => income.Deductions).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(income => income.NetAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(income => income.TaxableAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(income => income.NotIncomeAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(income => income.ImputationCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(income => income.ForeignTaxCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.HasIndex(income => new { income.ManagedFundId, income.Date }).IsUnique();
        builder.HasIndex(income => new { income.ManagedFundId, income.TaxYear, income.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(income => income.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundValuation>()
            .WithMany()
            .HasForeignKey(income => income.FundValuationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(income => income.ValuationRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(income => income.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(income => income.Lines)
            .WithOne()
            .HasForeignKey(line => line.FundIncomeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FundIncomeLines_FundIncomes_TenantId_FundIncomeId");
        builder.Navigation(income => income.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund income §6: the lines of a fund income (script 0110).</summary>
public class FundIncomeLineConfiguration : IEntityTypeConfiguration<FundIncomeLine>
{
    public void Configure(EntityTypeBuilder<FundIncomeLine> builder)
    {
        builder.ToTable("FundIncomeLines");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedOnAdd();
        builder.Ignore(line => line.Figures);
        builder.Property(line => line.Currency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(line => line.SourceAmount).HasColumnType("decimal(28,8)");
        builder.Property(line => line.FxRate).HasColumnType("decimal(18,8)");
        builder.Property(line => line.FxDate).HasColumnType("date");
        builder.Property(line => line.FxSource).HasMaxLength(50);
        builder.Property(line => line.Amount).HasColumnType("decimal(28,8)");
        builder.Property(line => line.Quantity).HasColumnType("decimal(18,8)");
        builder.Property(line => line.OpeningValue).HasColumnType("decimal(19,2)");
        builder.Property(line => line.FairDividendRate).HasColumnType("decimal(5,4)");
        builder.Property(line => line.ExDay).HasColumnType("date");
        builder.Property(line => line.ImputationCredit).HasColumnType("decimal(19,2)");
        builder.Property(line => line.ForeignTax).HasColumnType("decimal(19,2)");
        builder.HasIndex(line => new { line.FundIncomeId, line.Kind });
        builder.HasIndex(line => line.CorporateActionEntitlementId)
            .IsUnique()
            .HasFilter("[CorporateActionEntitlementId] IS NOT NULL");
        builder.HasIndex(line => line.TransactionId)
            .IsUnique()
            .HasFilter("[TransactionId] IS NOT NULL");
        builder.HasIndex(line => line.FundChargeAccrualId)
            .IsUnique()
            .HasFilter("[FundChargeAccrualId] IS NOT NULL");
        builder.HasOne<Instrument>()
            .WithMany()
            .HasForeignKey(line => line.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(line => line.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoredValuationLine>()
            .WithMany()
            .HasForeignKey(line => line.StoredValuationLineId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CorporateActionEntitlement>()
            .WithMany()
            .HasForeignKey(line => line.CorporateActionEntitlementId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(line => line.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundChargeAccrual>()
            .WithMany()
            .HasForeignKey(line => line.FundChargeAccrualId)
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
