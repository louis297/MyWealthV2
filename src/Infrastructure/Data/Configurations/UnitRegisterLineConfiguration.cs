using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund units §6: the lines of the unit register, which never change (script 0106).</summary>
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
        // Fund-dealing R19: their columns come with the script of that slice.
        builder.Ignore(line => line.Reason);
        builder.Ignore(line => line.DealingInstructionId);
        builder.Ignore(line => line.TransactionId);
        builder.HasIndex(line => line.PublicId).IsUnique();
        builder.HasIndex(line => new { line.ManagedFundId, line.Date });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(line => line.ManagedFundId)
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
