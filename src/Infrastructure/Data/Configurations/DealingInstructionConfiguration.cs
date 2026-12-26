using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund dealing §6: the applications and redemptions of units (script 0107).</summary>
public class DealingInstructionConfiguration : IEntityTypeConfiguration<DealingInstruction>
{
    public void Configure(EntityTypeBuilder<DealingInstruction> builder)
    {
        builder.ToTable("DealingInstructions");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.RequestedAmount).HasColumnType("decimal(18,4)");
        builder.Property(row => row.RequestedUnits).HasColumnType("decimal(18,8)");
        builder.Property(row => row.PricingDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.FirstPricingDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.Units).HasColumnType("decimal(18,8)");
        builder.Property(row => row.Price).HasColumnType("decimal(18,8)");
        builder.Property(row => row.Amount).HasColumnType("decimal(18,4)");
        builder.Property(row => row.Memo).HasMaxLength(DealingInstruction.MemoMaxLength);
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.Status, row.PricingDay });
        builder.HasIndex(row => new { row.TenantId, row.AccountId, row.Status });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(row => row.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(row => row.TransactionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitRegisterLine>()
            .WithMany()
            .HasForeignKey(row => row.UnitRegisterLineId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DealingSettlement>()
            .WithMany()
            .HasForeignKey(row => row.DealingSettlementId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.EnteredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.CancelledByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
