using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund-tax-statements §6: the records that an Inland Revenue file was made, which never change (script 0112).</summary>
public class InlandRevenueFileConfiguration : IEntityTypeConfiguration<InlandRevenueFile>
{
    public void Configure(EntityTypeBuilder<InlandRevenueFile> builder)
    {
        builder.ToTable("InlandRevenueFiles");
        builder.Property(file => file.PublicId).IsRequired();
        builder.Property(file => file.PeriodEnd).HasColumnType("date").IsRequired();
        builder.Property(file => file.Sha256).HasColumnType("binary(32)").IsRequired();
        builder.Property(file => file.MadeByName).HasMaxLength(200).IsRequired();
        builder.HasIndex(file => file.PublicId).IsUnique();
        builder.HasIndex(file => new { file.ManagedFundId, file.TaxYear, file.MadeAt });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(file => file.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundTaxQuarter>()
            .WithMany()
            .HasForeignKey(file => file.FundTaxQuarterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(file => file.MadeByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(file => file.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund-tax-statements R4, §6: the column of an IRD number.</summary>
internal static class IrdNumberColumn
{
    public static PropertyBuilder<IrdNumber?> HasIrdNumberColumn(this PropertyBuilder<IrdNumber?> property) =>
        property
            // EF never passes null to a value converter: NULL stays NULL (no number is stored).
            .HasConversion(number => number!.Digits, digits => FromColumn(digits))
            .HasColumnType("char(9)")
            .IsFixedLength()
            .HasMaxLength(IrdNumber.Length);

    /// <summary>R6: the message does not say the number.</summary>
    private static IrdNumber FromColumn(string digits) =>
        IrdNumber.TryParse(digits) ?? throw new InvalidOperationException("An IRD number column holds a value that is no IRD number.");
}
