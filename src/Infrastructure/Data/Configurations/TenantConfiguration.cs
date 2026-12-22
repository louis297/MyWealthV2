using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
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
        builder.Property(tenant => tenant.ComplianceReserved).IsRequired();
        builder.Property(tenant => tenant.BrokerConnection).HasMaxLength(50);
        builder.Property(tenant => tenant.ScreeningConnection).HasMaxLength(ScreeningConnectionState.ConnectionMaxLength);
        builder.Ignore(tenant => tenant.Screening);
        builder.Property(tenant => tenant.IdentityCheckConnection).HasMaxLength(IdentityCheckConnectionState.ConnectionMaxLength);
        builder.Ignore(tenant => tenant.Review);
        builder.Ignore(tenant => tenant.Advice);
        builder.Ignore(tenant => tenant.AssignmentNeedsAdvice);
        builder.Ignore(tenant => tenant.AdviceMonths);
        builder.Property(tenant => tenant.ClosedThrough).HasColumnType("date");
        builder.Property(tenant => tenant.RowVersion).IsRowVersion();
        builder.Ignore(tenant => tenant.AllowedCustodyModes);
        builder.Ignore(tenant => tenant.FirmDetails);
        builder.Ignore(tenant => tenant.RiskRatings);
        builder.HasMany(tenant => tenant.RiskRatingRows)
            .WithOne()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TenantRiskRatings_Tenants_TenantId");
        builder.Navigation(tenant => tenant.RiskRatingRows)
            .HasField("_riskRatingRows")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        // Account-monitoring R30: the monitoring settings in a table of their own (script 0090).
        builder.Ignore(tenant => tenant.Monitoring);
        builder.OwnsOne(tenant => tenant.MonitoringRow, settings =>
        {
            settings.ToTable("TenantMonitoringSettings");
            settings.WithOwner().HasForeignKey("TenantId");
            settings.Property<int>("TenantId").HasColumnName("TenantId");
            settings.HasKey("TenantId");
            settings.Ignore(row => row.Settings);
        });
        // Due-diligence-file-and-register R11: the record keeping settings in a table of their own (script 0091).
        builder.Ignore(tenant => tenant.RecordKeeping);
        builder.OwnsOne(tenant => tenant.RecordKeepingRow, settings =>
        {
            settings.ToTable("TenantRecordKeepingSettings");
            settings.WithOwner().HasForeignKey("TenantId");
            settings.Property<int>("TenantId").HasColumnName("TenantId");
            settings.HasKey("TenantId");
            settings.Ignore(row => row.Settings);
        });
        builder.Property(tenant => tenant.FirmName).HasMaxLength(FirmDetails.NameMaxLength);
        builder.Property(tenant => tenant.FirmAddress).HasMaxLength(FirmDetails.AddressMaxLength);
        builder.Property(tenant => tenant.FirmContact).HasMaxLength(FirmDetails.ContactMaxLength);
        builder.Property(tenant => tenant.FirmNote).HasMaxLength(FirmDetails.NoteMaxLength);
        builder.HasIndex(tenant => tenant.PublicId).IsUnique();
        builder.HasIndex(tenant => tenant.Name).IsUnique();
        builder.HasIndex(tenant => tenant.Code).IsUnique();
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(tenant => tenant.ReportingCurrency)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Due-diligence-decision §6: the risk ratings of a Tenant, by position (script 0084).</summary>
public class TenantRiskRatingConfiguration : IEntityTypeConfiguration<TenantRiskRating>
{
    public void Configure(EntityTypeBuilder<TenantRiskRating> builder)
    {
        builder.ToTable("TenantRiskRatings");
        builder.HasKey(row => new { row.TenantId, row.Position });
        builder.Ignore(row => row.Rating);
        builder.Property(row => row.Name).HasMaxLength(RiskRating.NameMaxLength).IsRequired();
        builder.HasIndex(row => new { row.TenantId, row.Name }).IsUnique();
    }
}
