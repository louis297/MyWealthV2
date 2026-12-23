using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.GoalProjections;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Goal-projections §6: the versions of the projection assumptions of a Tenant (script 0101). A row is never
/// updated.</summary>
public class ProjectionAssumptionsVersionConfiguration : IEntityTypeConfiguration<ProjectionAssumptionsVersion>
{
    public void Configure(EntityTypeBuilder<ProjectionAssumptionsVersion> builder)
    {
        builder.ToTable("ProjectionAssumptionVersions");
        builder.Property(version => version.Basis).HasMaxLength(ProjectionAssumptionsContent.BasisMaxLength);
        builder.Property(version => version.InflationPercent).HasPrecision(5, 2);
        builder.Property(version => version.ContributionGrowthPercent).HasPrecision(5, 2);
        builder.Property(version => version.SpendingReturnPercent).HasPrecision(5, 2);
        builder.Property(version => version.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(version => new { version.TenantId, version.Number }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(version => version.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectionAssumptionVersions_Tenants_TenantId");
        builder.HasMany(version => version.Returns)
            .WithOne()
            .HasForeignKey(row => row.VersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectionAssumptionReturns_ProjectionAssumptionVersions_TenantId_VersionId");
        builder.Navigation(version => version.Returns)
            .HasField("_returns")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Goal-projections §6: the returns of a version, each for the name of a risk profile.</summary>
public class ProjectionAssumptionReturnConfiguration : IEntityTypeConfiguration<ProjectionAssumptionReturn>
{
    public void Configure(EntityTypeBuilder<ProjectionAssumptionReturn> builder)
    {
        builder.ToTable("ProjectionAssumptionReturns");
        builder.HasKey(row => new { row.VersionId, row.Position });
        builder.Property(row => row.Position).ValueGeneratedNever();
        builder.Property(row => row.ProfileName).HasMaxLength(RiskQuestionnaireContent.ProfileNameMaxLength).IsRequired();
        builder.Property(row => row.ReturnPercent).HasPrecision(5, 2);
        builder.HasIndex(row => new { row.VersionId, row.ProfileName }).IsUnique();
    }
}
