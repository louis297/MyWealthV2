using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Portfolio-purpose §6: script 0096 owns the table and its composite tenant FK.</summary>
public class InstrumentAssetCategoryConfiguration : IEntityTypeConfiguration<InstrumentAssetCategory>
{
    public void Configure(EntityTypeBuilder<InstrumentAssetCategory> builder)
    {
        builder.ToTable("InstrumentAssetCategories");
        builder.Property(row => row.Category).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(row => row.Percent).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(row => new { row.InstrumentId, row.Category }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
