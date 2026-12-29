using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund update §6: the texts of the fund update of a managed fund (script 0113).</summary>
public class FundUpdateSettingsConfiguration : IEntityTypeConfiguration<FundUpdateSettings>
{
    public void Configure(EntityTypeBuilder<FundUpdateSettings> builder)
    {
        builder.ToTable("FundUpdateSettings");
        builder.Property(row => row.SchemeName).HasMaxLength(200);
        builder.Property(row => row.Description).HasMaxLength(1000);
        builder.Property(row => row.RiskProfileUrl).HasMaxLength(300);
        builder.Property(row => row.OfferRegisterUrl).HasMaxLength(300);
        builder.Property(row => row.CurrencyHedging).HasMaxLength(500);
        builder.Property(row => row.Notes).HasMaxLength(2000);
        builder.Property(row => row.StatedRiskCategory).HasConversion<byte?>().HasColumnType("tinyint");
        builder.Property(row => row.StatedRiskBasis).HasMaxLength(1000);
        builder.Property(row => row.UpdatedByName).HasMaxLength(200).IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();
        builder.HasIndex(row => row.ManagedFundId).IsUnique();
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(row => row.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(row => row.KeyPersonnel)
            .WithOne()
            .HasForeignKey(person => person.FundUpdateSettingsId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(row => row.KeyPersonnel)
            .HasField("_keyPersonnel")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund update §6: the people of the settings (script 0113).</summary>
public class FundKeyPersonConfiguration : IEntityTypeConfiguration<FundKeyPerson>
{
    public void Configure(EntityTypeBuilder<FundKeyPerson> builder)
    {
        builder.ToTable("FundKeyPersonnel");
        builder.Property(person => person.Name).HasMaxLength(200).IsRequired();
        builder.Property(person => person.Title).HasMaxLength(200).IsRequired();
        builder.Property(person => person.PositionSince).HasColumnType("date").IsRequired();
        builder.Property(person => person.OtherTitle).HasMaxLength(200);
        builder.Property(person => person.OtherOrganisation).HasMaxLength(200);
        builder.HasIndex(person => new { person.FundUpdateSettingsId, person.Position }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(person => person.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund update §6: the target investment mix of a managed fund, as dated rows (script 0113).</summary>
public class FundTargetInvestmentMixConfiguration : IEntityTypeConfiguration<FundTargetInvestmentMix>
{
    public void Configure(EntityTypeBuilder<FundTargetInvestmentMix> builder)
    {
        builder.ToTable("FundTargetInvestmentMixes");
        builder.Ignore(mix => mix.Limits);
        builder.Property(mix => mix.PublicId).IsRequired();
        builder.Property(mix => mix.EffectiveFrom).HasColumnType("date");
        builder.Property(mix => mix.RowVersion).IsRowVersion();
        builder.HasIndex(mix => mix.PublicId).IsUnique();
        builder.HasIndex(mix => new { mix.ManagedFundId, mix.EffectiveFrom })
            .IsUnique()
            .HasFilter("[EffectiveFrom] IS NOT NULL");
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(mix => mix.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(mix => mix.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(mix => mix.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(mix => mix.Rows)
            .WithOne()
            .HasForeignKey(row => row.FundTargetInvestmentMixId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_FundTargetInvestmentMixRows_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId");
        builder.Navigation(mix => mix.Rows)
            .HasField("_rows")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund update §6: the part of a target investment mix in one asset category (script 0113).</summary>
public class FundTargetInvestmentMixRowConfiguration : IEntityTypeConfiguration<FundTargetInvestmentMixRow>
{
    public void Configure(EntityTypeBuilder<FundTargetInvestmentMixRow> builder)
    {
        builder.ToTable("FundTargetInvestmentMixRows");
        builder.Property(row => row.Category).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(row => row.Percent).HasColumnName("PercentValue").HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        // Fund limits R5 (script 0114).
        builder.Ignore(row => row.Range);
        builder.Property(row => row.Min).HasColumnName("MinPercent").HasColumnType("tinyint").HasConversion<byte?>();
        builder.Property(row => row.Max).HasColumnName("MaxPercent").HasColumnType("tinyint").HasConversion<byte?>();
        builder.HasIndex(row => new { row.FundTargetInvestmentMixId, row.Category }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund update §6: the released executions of the Fund Update, never deleted (script 0113).</summary>
public class FundUpdateReleaseConfiguration : IEntityTypeConfiguration<FundUpdateRelease>
{
    public void Configure(EntityTypeBuilder<FundUpdateRelease> builder)
    {
        builder.ToTable("FundUpdateReleases");
        builder.Ignore(release => release.IsCurrent);
        builder.Property(release => release.PublicId).IsRequired();
        builder.Property(release => release.QuarterEnd).HasColumnType("date").IsRequired();
        builder.Property(release => release.ReleasedByName).HasMaxLength(200).IsRequired();
        builder.Property(release => release.WithdrawnReason).HasMaxLength(FundUpdateRelease.WithdrawnReasonMaxLength);
        builder.Property(release => release.WithdrawnByName).HasMaxLength(200);
        builder.HasIndex(release => release.PublicId).IsUnique();
        builder.HasIndex(release => new { release.ManagedFundId, release.QuarterEnd })
            .IsUnique()
            .HasFilter("[ReplacedAt] IS NULL AND [WithdrawnAt] IS NULL");
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(release => release.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReportExecution>()
            .WithMany()
            .HasForeignKey(release => release.ReportExecutionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(release => release.ReleasedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(release => release.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(release => release.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
