using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund charges §6: the payments of fund charges to the firm (script 0108).</summary>
public class FundChargePaymentConfiguration : IEntityTypeConfiguration<FundChargePayment>
{
    public void Configure(EntityTypeBuilder<FundChargePayment> builder)
    {
        builder.ToTable("FundChargePayments");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.PeriodFrom).HasColumnType("date").IsRequired();
        builder.Property(row => row.PeriodTo).HasColumnType("date").IsRequired();
        builder.Property(row => row.AccruedAmount).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(row => row.AverageBase).HasColumnType("decimal(18,4)");
        builder.Property(row => row.Currency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.Reference).HasColumnType("varchar(18)").IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.Reference }).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.PeriodTo })
            .IsUnique()
            .HasFilter("[Kind] = 0")
            .HasDatabaseName("UX_FundChargePayments_ManagedFundId_PeriodTo_ManagementFee");
        builder.HasIndex(row => new { row.TenantId, row.Status });
        builder.HasIndex(row => new { row.ManagedFundId, row.Kind, row.FundExpenseId, row.PeriodTo });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundExpense>()
            .WithMany()
            .HasForeignKey(row => row.FundExpenseId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClientMoneyAccount>()
            .WithMany()
            .HasForeignKey(row => row.FundBankAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FirmBankAccount>()
            .WithMany()
            .HasForeignKey(row => row.FirmBankAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(row => row.FeeTransactionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.RequestedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(row => row.ValuationRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(row => row.Currency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
