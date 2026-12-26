using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund charges §6: one accrual row per fund charge and UTC day (script 0108).</summary>
public class FundChargeAccrualConfiguration : IEntityTypeConfiguration<FundChargeAccrual>
{
    public void Configure(EntityTypeBuilder<FundChargeAccrual> builder)
    {
        builder.ToTable("FundChargeAccruals");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).ValueGeneratedOnAdd();
        builder.Property(row => row.Date).HasColumnName("AccrualDate").HasColumnType("date").IsRequired();
        builder.Property(row => row.Base).HasColumnType("decimal(18,4)");
        builder.Property(row => row.RatePercent).HasColumnType("decimal(7,4)");
        builder.Property(row => row.Amount).HasColumnType("decimal(18,8)").IsRequired();
        builder.HasIndex(row => new { row.ManagedFundId, row.Date })
            .IsUnique()
            .HasFilter("[Kind] = 0")
            .HasDatabaseName("UX_FundChargeAccruals_ManagedFundId_AccrualDate_ManagementFee");
        builder.HasIndex(row => new { row.FundExpenseId, row.Date })
            .IsUnique()
            .HasFilter("[Kind] = 1")
            .HasDatabaseName("UX_FundChargeAccruals_FundExpenseId_AccrualDate_Expense");
        builder.HasIndex(row => new { row.ManagedFundId, row.Kind, row.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundValuation>()
            .WithMany()
            .HasForeignKey(row => row.FundValuationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundExpense>()
            .WithMany()
            .HasForeignKey(row => row.FundExpenseId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ManagementFeeRate>()
            .WithMany()
            .HasForeignKey(row => row.ManagementFeeRateId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
