using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund charges §6: the expenses of a managed fund (script 0108).</summary>
public class FundExpenseConfiguration : IEntityTypeConfiguration<FundExpense>
{
    public void Configure(EntityTypeBuilder<FundExpense> builder)
    {
        builder.ToTable("FundExpenses");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.Name).HasMaxLength(FundExpense.NameMaxLength).IsRequired();
        builder.Property(row => row.Currency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.From).HasColumnName("FromDate").HasColumnType("date").IsRequired();
        builder.Property(row => row.To).HasColumnName("ToDate").HasColumnType("date").IsRequired();
        builder.Property(row => row.LastDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.DailyAmount).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(row => row.Memo).HasMaxLength(FundExpense.MemoMaxLength);
        builder.Property(row => row.StopReason).HasMaxLength(FundExpense.StopReasonMaxLength);
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.Status, row.From });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(row => row.Currency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.EnteredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.ApprovedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.StoppedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
