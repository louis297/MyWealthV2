using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund dealing §6: the payments between the Customers' pool and the pool of a fund (script 0107).</summary>
public class DealingSettlementConfiguration : IEntityTypeConfiguration<DealingSettlement>
{
    public void Configure(EntityTypeBuilder<DealingSettlement> builder)
    {
        builder.ToTable("DealingSettlements");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.PricingDay).HasColumnType("date").IsRequired();
        builder.Property(row => row.Currency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.Reference).HasColumnType("varchar(18)").IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.ManagedFundId, row.PricingDay, row.Direction }).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.Reference }).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.Status });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClientMoneyAccount>()
            .WithMany()
            .HasForeignKey(row => row.ClientMoneyAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClientMoneyAccount>()
            .WithMany()
            .HasForeignKey(row => row.FundBankAccountId)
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
