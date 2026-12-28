using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund pricing errors §6: the pricing errors of a managed fund (script 0109).</summary>
public class PricingErrorConfiguration : IEntityTypeConfiguration<PricingError>
{
    public void Configure(EntityTypeBuilder<PricingError> builder)
    {
        builder.ToTable("PricingErrors");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.Cause).HasMaxLength(PricingError.CauseMaxLength).IsRequired();
        builder.Property(row => row.NoticeText).HasMaxLength(PricingError.NoticeTextMaxLength);
        builder.Property(row => row.FoundOn).HasColumnType("date").IsRequired();
        builder.Property(row => row.FirstDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.LastDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.Currency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(row => row.MinimumCompensationAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.FundLoss).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.ManagementFeeExcess).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(row => row.FirmPaymentAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.OutcomeReason).HasMaxLength(PricingError.OutcomeReasonMaxLength);
        builder.Property(row => row.AppliedDay).HasColumnType("date");
        builder.Property(row => row.FirmPaymentReference).HasColumnType("varchar(18)").IsRequired();
        builder.Property(row => row.CorrectedOn).HasColumnType("date");
        builder.Property(row => row.PreventionSteps).HasMaxLength(PricingError.PreventionStepsMaxLength);
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.FirmPaymentReference }).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.Status, row.LastDay });
        builder.HasMany(row => row.Days)
            .WithOne()
            .HasForeignKey(day => day.PricingErrorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(row => row.Days).HasField("_days").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(row => row.Deals)
            .WithOne()
            .HasForeignKey(deal => deal.PricingErrorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(row => row.Deals).HasField("_deals").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(row => row.Lines)
            .WithOne(line => line.PricingError)
            .HasForeignKey(line => line.PricingErrorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(row => row.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(row => row.Currency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(row => row.ValuationRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(row => row.FirmPaymentTransactionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.EnteredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.ProposedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.ApprovedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund pricing errors §6: the days of a pricing error (script 0109).</summary>
public class PricingErrorDayConfiguration : IEntityTypeConfiguration<PricingErrorDay>
{
    public void Configure(EntityTypeBuilder<PricingErrorDay> builder)
    {
        builder.ToTable("PricingErrorDays");
        builder.Property(day => day.Date).HasColumnName("PriceDate").HasColumnType("date").IsRequired();
        builder.Property(day => day.PublishedPrice).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(day => day.PricedNetAssetValue).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(day => day.UnitsOnIssue).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(day => day.CorrectNetAssetValue).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(day => day.CorrectPrice).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(day => day.ErrorPercent).HasColumnType("decimal(9,2)").IsRequired();
        builder.Property(day => day.ThresholdPercent).HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(day => day.ManagementFeeExcess).HasColumnType("decimal(18,8)").IsRequired();
        builder.HasIndex(day => new { day.PricingErrorId, day.Date }).IsUnique();
        builder.HasIndex(day => day.UnitPriceId).IsUnique().HasFilter("[Live] = 1");
        builder.HasOne<UnitPrice>()
            .WithMany()
            .HasForeignKey(day => day.UnitPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(day => day.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund pricing errors §6: the deals at the price of a day of a pricing error (scripts 0109, 0111).</summary>
public class PricingErrorDealConfiguration : IEntityTypeConfiguration<PricingErrorDeal>
{
    public void Configure(EntityTypeBuilder<PricingErrorDeal> builder)
    {
        builder.ToTable("PricingErrorDeals");
        builder.HasKey(deal => deal.Id);
        builder.Property(deal => deal.Id).ValueGeneratedOnAdd();
        builder.Property(deal => deal.HeldBefore).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(deal => deal.Units).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(deal => deal.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(deal => deal.CorrectUnits).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(deal => deal.CorrectAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(deal => deal.UnitsShort).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(deal => deal.CashShort).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(deal => deal.LossUnits).HasColumnType("decimal(28,12)").IsRequired();
        builder.Property(deal => deal.Loss).HasColumnType("decimal(18,4)").IsRequired();
        builder.HasIndex(deal => new { deal.PricingErrorId, deal.DealingInstructionId })
            .IsUnique()
            .HasFilter("[DealingInstructionId] IS NOT NULL");
        builder.HasIndex(deal => new { deal.PricingErrorId, deal.FundTaxLineId })
            .IsUnique()
            .HasFilter("[FundTaxLineId] IS NOT NULL");
        builder.HasOne(deal => deal.Day)
            .WithMany()
            .HasForeignKey(deal => deal.PricingErrorDayId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(deal => deal.CompensationLine)
            .WithMany()
            .HasForeignKey(deal => deal.CompensationLineId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DealingInstruction>()
            .WithMany()
            .HasForeignKey(deal => deal.DealingInstructionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundTaxLine>()
            .WithMany()
            .HasForeignKey(deal => deal.FundTaxLineId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(deal => deal.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund pricing errors §6: what each account is owed, or gained, by a pricing error (script 0109).</summary>
public class PricingErrorCompensationLineConfiguration : IEntityTypeConfiguration<PricingErrorCompensationLine>
{
    public void Configure(EntityTypeBuilder<PricingErrorCompensationLine> builder)
    {
        builder.ToTable("PricingErrorCompensationLines");
        builder.Property(line => line.PublicId).IsRequired();
        builder.Property(line => line.LossUnits).HasColumnType("decimal(28,12)").IsRequired();
        builder.Property(line => line.Loss).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(line => line.Units).HasColumnType("decimal(18,8)");
        builder.Property(line => line.Amount).HasColumnType("decimal(18,4)");
        builder.Property(line => line.PaidOutsideOn).HasColumnType("date");
        builder.Property(line => line.PaidOutsideNote).HasMaxLength(PricingErrorCompensationLine.PaidOutsideNoteMaxLength);
        builder.Property(line => line.RowVersion).IsRowVersion();
        builder.HasIndex(line => line.PublicId).IsUnique();
        builder.HasIndex(line => new { line.PricingErrorId, line.AccountId }).IsUnique();
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(line => line.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(line => line.TransactionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitRegisterLine>()
            .WithMany()
            .HasForeignKey(line => line.UnitRegisterLineId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DealingSettlement>()
            .WithMany()
            .HasForeignKey(line => line.DealingSettlementId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.PaidOutsideByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(line => line.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
