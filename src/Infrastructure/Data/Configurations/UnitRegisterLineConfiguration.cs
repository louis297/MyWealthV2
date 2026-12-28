using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund units §6: the lines of the unit register, which never change (scripts 0106, 0107, 0109, 0111).</summary>
public class UnitRegisterLineConfiguration : IEntityTypeConfiguration<UnitRegisterLine>
{
    public void Configure(EntityTypeBuilder<UnitRegisterLine> builder)
    {
        builder.ToTable("UnitRegisterLines");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedOnAdd();
        builder.Property(line => line.PublicId).IsRequired();
        builder.Property(line => line.Date).HasColumnName("EffectiveDate").HasColumnType("date").IsRequired();
        builder.Property(line => line.Units).HasColumnType("decimal(18,8)").IsRequired();
        builder.HasIndex(line => line.PublicId).IsUnique();
        builder.HasIndex(line => new { line.ManagedFundId, line.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(line => line.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => line.DealingInstructionId).IsUnique().HasFilter("[DealingInstructionId] IS NOT NULL");
        builder.HasOne<DealingInstruction>()
            .WithMany()
            .HasForeignKey(line => line.DealingInstructionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => line.PricingErrorCompensationLineId).IsUnique().HasFilter("[PricingErrorCompensationLineId] IS NOT NULL");
        builder.HasOne<PricingErrorCompensationLine>()
            .WithMany()
            .HasForeignKey(line => line.PricingErrorCompensationLineId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => line.FundTaxLineId).IsUnique().HasFilter("[FundTaxLineId] IS NOT NULL");
        builder.HasOne<FundTaxLine>()
            .WithMany()
            .HasForeignKey(line => line.FundTaxLineId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(line => line.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);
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
