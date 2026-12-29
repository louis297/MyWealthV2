using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Managed funds §6: a managed fund of a Tenant (script 0104).</summary>
public class ManagedFundConfiguration : IEntityTypeConfiguration<ManagedFund>
{
    public void Configure(EntityTypeBuilder<ManagedFund> builder)
    {
        builder.ToTable("ManagedFunds");
        builder.Property(fund => fund.PublicId).IsRequired();
        builder.Property(fund => fund.Name).HasMaxLength(ManagedFund.NameMaxLength).IsRequired();
        builder.Property(fund => fund.BaseCurrency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(fund => fund.SupervisorName).HasMaxLength(ManagedFund.SupervisorNameMaxLength);
        builder.Property(fund => fund.CustodianName).HasMaxLength(ManagedFund.CustodianNameMaxLength);
        builder.Property(fund => fund.IsActive)
            .HasComputedColumnSql(
                "ISNULL(CAST(CASE WHEN [Status] = 0 THEN 1 ELSE 0 END AS bit), 0)",
                stored: true);
        // Fund valuation R6 (script 0105).
        builder.Property(fund => fund.ValuedThrough).HasColumnType("date");
        // Fund units R8, R33 (script 0106).
        builder.Property(fund => fund.LaunchPrice).HasColumnType("decimal(18,8)");
        builder.Property(fund => fund.PricedThrough).HasColumnType("date");
        builder.Property(fund => fund.DealtThrough).HasColumnType("date");
        // Fund income R9 (script 0110).
        builder.Property(fund => fund.IncomeThrough).HasColumnType("date");
        // Fund tax R9 (script 0111).
        builder.Property(fund => fund.AttributedThrough).HasColumnType("date");
        // Fund limits R8 (script 0114).
        builder.Property(fund => fund.LimitsCheckedThrough).HasColumnType("date");
        builder.Property(fund => fund.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(fund => fund.RowVersion).IsRowVersion();
        builder.HasIndex(fund => fund.PublicId).IsUnique();
        builder.HasIndex(fund => new { fund.TenantId, fund.Name }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(fund => fund.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(fund => fund.BaseCurrency)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
