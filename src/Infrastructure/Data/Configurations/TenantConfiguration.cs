using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");
        builder.Property(tenant => tenant.Name).HasMaxLength(200).IsRequired();
        builder.Property(tenant => tenant.Code).HasMaxLength(50).IsRequired();
        builder.Property(tenant => tenant.PublicId).IsRequired();
        builder.Property(tenant => tenant.ReportingCurrency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(tenant => tenant.IsActive).IsRequired();
        builder.Property(tenant => tenant.BrokerConnection).HasMaxLength(50);
        builder.Property(tenant => tenant.ClosedThrough).HasColumnType("date");
        builder.Property(tenant => tenant.RowVersion).IsRowVersion();
        builder.Ignore(tenant => tenant.AllowedCustodyModes);
        builder.Ignore(tenant => tenant.FirmDetails);
        builder.Ignore(tenant => tenant.FirmName);
        builder.Ignore(tenant => tenant.FirmAddress);
        builder.Ignore(tenant => tenant.FirmContact);
        builder.Ignore(tenant => tenant.FirmNote);
        builder.HasIndex(tenant => tenant.PublicId).IsUnique();
        builder.HasIndex(tenant => tenant.Name).IsUnique();
        builder.HasIndex(tenant => tenant.Code).IsUnique();
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(tenant => tenant.ReportingCurrency)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
