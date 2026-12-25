using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

public class InstrumentConfiguration : IEntityTypeConfiguration<Instrument>
{
    public void Configure(EntityTypeBuilder<Instrument> builder)
    {
        builder.ToTable("Instruments");
        builder.Property(instrument => instrument.Symbol).HasMaxLength(32).IsRequired();
        builder.Property(instrument => instrument.Name).HasMaxLength(200).IsRequired();
        builder.Property(instrument => instrument.PublicId).IsRequired();
        builder.Property(instrument => instrument.QuoteCurrency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(instrument => instrument.IsActive).IsRequired();
        builder.Property(instrument => instrument.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(instrument => instrument.RowVersion).IsRowVersion();
        builder.Property(instrument => instrument.IssuerCountry).HasColumnType("char(2)").IsFixedLength();
        builder.Property(instrument => instrument.AssetCategoryNote).HasMaxLength(Instrument.MaxNoteLength);
        builder.HasIndex(instrument => instrument.PublicId).IsUnique();
        builder.HasIndex(instrument => new { instrument.TenantId, instrument.Symbol }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(instrument => instrument.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(instrument => instrument.QuoteCurrency)
            .OnDelete(DeleteBehavior.Restrict);
        // Fund units R3 (script 0106): the fund an Instrument is the unit of, at most one unit per fund.
        builder.HasIndex(instrument => instrument.ManagedFundId).IsUnique().HasFilter("[ManagedFundId] IS NOT NULL");
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(instrument => instrument.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        // Instrument-tax-attributes R16: a row the write leaves out is deleted with the Instrument's save.
        builder.HasMany(instrument => instrument.FifTreatments)
            .WithOne()
            .HasForeignKey(row => row.InstrumentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(instrument => instrument.FifTreatments)
            .HasField("_fifTreatments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        // Portfolio-purpose R8: as above.
        builder.HasMany(instrument => instrument.AssetCategories)
            .WithOne()
            .HasForeignKey(row => row.InstrumentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(instrument => instrument.AssetCategories)
            .HasField("_assetCategories")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
