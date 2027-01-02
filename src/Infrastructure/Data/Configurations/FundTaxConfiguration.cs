using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund tax §6: the investor rate notices of a Customer, which never change (script 0111).</summary>
public class InvestorRateNoticeConfiguration : IEntityTypeConfiguration<InvestorRateNotice>
{
    public void Configure(EntityTypeBuilder<InvestorRateNotice> builder)
    {
        builder.ToTable("CustomerInvestorRateNotices");
        builder.Property(notice => notice.PublicId).IsRequired();
        builder.Property(notice => notice.RatePercent).HasColumnType("decimal(4,1)").IsRequired();
        builder.Property(notice => notice.NotifiedOn).HasColumnType("date").IsRequired();
        builder.HasIndex(notice => notice.PublicId).IsUnique();
        builder.HasIndex(notice => new { notice.UserId, notice.NotifiedOn, notice.Id });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(notice => notice.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(notice => notice.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(notice => notice.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund tax §6: one attribution per fund income (script 0111).</summary>
public class FundAttributionConfiguration : IEntityTypeConfiguration<FundAttribution>
{
    public void Configure(EntityTypeBuilder<FundAttribution> builder)
    {
        builder.ToTable("FundAttributions");
        builder.HasKey(attribution => attribution.Id);
        builder.Property(attribution => attribution.Id).ValueGeneratedOnAdd();
        builder.Property(attribution => attribution.Date).HasColumnName("AttributionDate").HasColumnType("date").IsRequired();
        builder.Property(attribution => attribution.UnitsOnIssue).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(attribution => attribution.TaxableAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(attribution => attribution.AttributedAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(attribution => attribution.UnattributedAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(attribution => attribution.ImputationCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(attribution => attribution.ForeignTaxCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.HasIndex(attribution => new { attribution.ManagedFundId, attribution.Date }).IsUnique();
        builder.HasIndex(attribution => attribution.FundIncomeId).IsUnique();
        builder.HasIndex(attribution => new { attribution.ManagedFundId, attribution.TaxYear, attribution.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(attribution => attribution.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundIncome>()
            .WithMany()
            .HasForeignKey(attribution => attribution.FundIncomeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(attribution => attribution.ValuationRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(attribution => attribution.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(attribution => attribution.Lines)
            .WithOne()
            .HasForeignKey(line => line.FundAttributionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FundAttributionLines_FundAttributions_TenantId_FundAttributionId");
        builder.Navigation(attribution => attribution.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund tax §6: the share of each Account in an attribution (script 0111).</summary>
public class FundAttributionLineConfiguration : IEntityTypeConfiguration<FundAttributionLine>
{
    public void Configure(EntityTypeBuilder<FundAttributionLine> builder)
    {
        builder.ToTable("FundAttributionLines");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedOnAdd();
        builder.Property(line => line.Units).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(line => line.Amount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(line => line.ImputationCredit).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(line => line.ForeignTaxCredit).HasColumnType("decimal(28,8)").IsRequired();
        builder.HasIndex(line => new { line.FundAttributionId, line.AccountId }).IsUnique();
        builder.HasIndex(line => new { line.AccountId, line.FundAttributionId });
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(line => line.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(line => line.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund tax §6: the tax of a managed fund for a quarter (script 0111).</summary>
public class FundTaxQuarterConfiguration : IEntityTypeConfiguration<FundTaxQuarter>
{
    public void Configure(EntityTypeBuilder<FundTaxQuarter> builder)
    {
        builder.ToTable("FundTaxQuarters");
        builder.Ignore(quarter => quarter.Allowed);
        builder.Ignore(quarter => quarter.Outstanding);
        builder.Property(quarter => quarter.PublicId).IsRequired();
        builder.Property(quarter => quarter.Quarter).HasConversion<byte>().HasColumnType("tinyint").IsRequired();
        builder.Property(quarter => quarter.From).HasColumnName("FromDate").HasColumnType("date").IsRequired();
        builder.Property(quarter => quarter.To).HasColumnName("ToDate").HasColumnType("date").IsRequired();
        builder.Property(quarter => quarter.ReleaseReason).HasMaxLength(FundTaxQuarter.ReleaseReasonMaxLength);
        builder.Property(quarter => quarter.AttributedAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(quarter => quarter.AppliedDay).HasColumnType("date");
        builder.Property(quarter => quarter.Price).HasColumnType("decimal(18,8)");
        builder.Property(quarter => quarter.UnitsCancelled).HasColumnType("decimal(18,8)");
        builder.Property(quarter => quarter.UnitsIssued).HasColumnType("decimal(18,8)");
        builder.Property(quarter => quarter.TaxPayable).HasColumnType("decimal(19,2)");
        builder.Property(quarter => quarter.PaidAmount).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(quarter => quarter.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(quarter => quarter.RowVersion).IsRowVersion();
        builder.HasIndex(quarter => quarter.PublicId).IsUnique();
        builder.HasIndex(quarter => new { quarter.ManagedFundId, quarter.TaxYear, quarter.Quarter }).IsUnique();
        builder.HasMany(quarter => quarter.Lines)
            .WithOne(line => line.FundTaxQuarter)
            .HasForeignKey(line => line.FundTaxQuarterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(quarter => quarter.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(quarter => quarter.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(quarter => quarter.WorkedOutRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(quarter => quarter.AppliedRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(quarter => quarter.ReleasedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(quarter => quarter.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund tax §6: a line of the bank that paid the tax of a managed fund, never changed (script 0116).</summary>
public class FundTaxPaymentConfiguration : IEntityTypeConfiguration<FundTaxPayment>
{
    public void Configure(EntityTypeBuilder<FundTaxPayment> builder)
    {
        builder.ToTable("FundTaxPayments");
        builder.Property(payment => payment.PublicId).IsRequired();
        builder.Property(payment => payment.Amount).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(payment => payment.Difference).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(payment => payment.DifferenceReason).HasMaxLength(FundTaxPayment.DifferenceReasonMaxLength);
        builder.HasIndex(payment => payment.PublicId).IsUnique();
        builder.HasIndex(payment => payment.StatementLineId).IsUnique();
        builder.HasIndex(payment => payment.TransactionId).IsUnique();
        builder.HasIndex(payment => new { payment.ManagedFundId, payment.Id });
        builder.HasMany(payment => payment.Parts)
            .WithOne()
            .HasForeignKey(part => part.FundTaxPaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(payment => payment.Parts).HasField("_parts").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(payment => payment.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BankStatementLine>()
            .WithMany()
            .HasForeignKey(payment => payment.StatementLineId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(payment => payment.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(payment => payment.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(payment => payment.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund tax §6: what a payment settled of each quarter (script 0116).</summary>
public class FundTaxPaymentPartConfiguration : IEntityTypeConfiguration<FundTaxPaymentPart>
{
    public void Configure(EntityTypeBuilder<FundTaxPaymentPart> builder)
    {
        builder.ToTable("FundTaxPaymentParts");
        builder.HasKey(part => part.Id);
        builder.Property(part => part.Id).ValueGeneratedOnAdd();
        builder.Property(part => part.Amount).HasColumnType("decimal(19,2)").IsRequired();
        builder.HasIndex(part => new { part.FundTaxPaymentId, part.FundTaxQuarterId }).IsUnique();
        builder.HasIndex(part => part.FundTaxQuarterId);
        builder.HasOne<FundTaxQuarter>()
            .WithMany()
            .HasForeignKey(part => part.FundTaxQuarterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(part => part.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund tax §6: the part of each Account in a fund tax quarter (script 0111).</summary>
public class FundTaxLineConfiguration : IEntityTypeConfiguration<FundTaxLine>
{
    public void Configure(EntityTypeBuilder<FundTaxLine> builder)
    {
        builder.ToTable("FundTaxLines");
        builder.Ignore(line => line.CarriedToNextQuarter);
        builder.Property(line => line.PublicId).IsRequired();
        builder.Property(line => line.AttributedAmount).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(line => line.RatePercent).HasColumnType("decimal(4,1)").IsRequired();
        builder.Property(line => line.Tax).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ImputationCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ImputationCreditsUsed).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ForeignTaxCredits).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ForeignTaxCreditsBroughtForward).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ForeignTaxCreditsUsed).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ForeignTaxCreditsCarriedForward).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.ForeignTaxCreditsForfeited).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.NetTax).HasColumnType("decimal(19,2)").IsRequired();
        builder.Property(line => line.AppliedRatePercent).HasColumnType("decimal(4,1)");
        builder.Property(line => line.Price).HasColumnType("decimal(18,8)");
        builder.Property(line => line.HeldBefore).HasColumnType("decimal(18,8)");
        builder.Property(line => line.Units).HasColumnType("decimal(18,8)");
        builder.Property(line => line.Amount).HasColumnType("decimal(19,2)");
        builder.HasIndex(line => line.PublicId).IsUnique();
        builder.HasIndex(line => new { line.FundTaxQuarterId, line.AccountId }).IsUnique();
        builder.HasIndex(line => new { line.AccountId, line.FundTaxQuarterId });
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(line => line.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.CustomerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InvestorRateNotice>()
            .WithMany()
            .HasForeignKey(line => line.InvestorRateNoticeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(line => line.TransactionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(line => line.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
