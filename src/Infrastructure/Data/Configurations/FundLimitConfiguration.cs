using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fund limits §6: one check per fund and UTC day, never changed (script 0114).</summary>
public class FundLimitCheckConfiguration : IEntityTypeConfiguration<FundLimitCheck>
{
    public void Configure(EntityTypeBuilder<FundLimitCheck> builder)
    {
        builder.ToTable("FundLimitChecks");
        builder.HasKey(check => check.Id);
        builder.Property(check => check.Id).ValueGeneratedOnAdd();
        builder.Property(check => check.Date).HasColumnName("CheckDate").HasColumnType("date").IsRequired();
        builder.Property(check => check.UnitsOnIssue).HasColumnType("decimal(28,8)").IsRequired();
        builder.Property(check => check.LargestInvestorPercent).HasColumnType("decimal(9,4)");
        builder.Property(check => check.MixTotal).HasColumnType("decimal(18,4)");
        builder.Property(check => check.UnknownPercent).HasColumnType("decimal(9,2)");
        builder.HasIndex(check => new { check.ManagedFundId, check.Date }).IsUnique();
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(check => check.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FundTargetInvestmentMix>()
            .WithMany()
            .HasForeignKey(check => check.FundTargetInvestmentMixId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ValuationRun>()
            .WithMany()
            .HasForeignKey(check => check.ValuationRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(check => check.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(check => check.Lines)
            .WithOne()
            .HasForeignKey(line => line.FundLimitCheckId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(check => check.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund limits §6: a limit of a check (script 0114).</summary>
public class FundLimitCheckLineConfiguration : IEntityTypeConfiguration<FundLimitCheckLine>
{
    public void Configure(EntityTypeBuilder<FundLimitCheckLine> builder)
    {
        builder.ToTable("FundLimitCheckLines");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedOnAdd();
        builder.Property(line => line.Kind).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(line => line.Category).HasColumnType("tinyint").HasConversion<byte?>();
        builder.Property(line => line.Measured).HasColumnType("decimal(9,4)");
        builder.Property(line => line.Min).HasColumnName("MinValue");
        builder.Property(line => line.Max).HasColumnName("MaxValue");
        builder.Property(line => line.Status).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(line => line.Reason).HasColumnType("tinyint").HasConversion<byte?>();
        builder.HasIndex(line => new { line.FundLimitCheckId, line.Kind, line.Category }).IsUnique();
        builder.HasOne(line => line.Breach)
            .WithMany()
            .HasForeignKey(line => line.FundLimitBreachId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(line => line.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fund limits §6: the limit breaches of a fund, never deleted (script 0114).</summary>
public class FundLimitBreachConfiguration : IEntityTypeConfiguration<FundLimitBreach>
{
    public void Configure(EntityTypeBuilder<FundLimitBreach> builder)
    {
        builder.ToTable("FundLimitBreaches");
        builder.Ignore(breach => breach.CurrentAssessment);
        builder.Property(breach => breach.PublicId).IsRequired();
        builder.Property(breach => breach.Source).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(breach => breach.Group).HasColumnName("LimitGroup").HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(breach => breach.Kind).HasColumnType("tinyint").HasConversion<byte?>();
        builder.Property(breach => breach.Category).HasColumnType("tinyint").HasConversion<byte?>();
        builder.Property(breach => breach.Title).HasMaxLength(FundLimitBreach.TitleMaxLength);
        builder.Property(breach => breach.Description).HasMaxLength(FundLimitBreach.DescriptionMaxLength);
        builder.Property(breach => breach.Status).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(breach => breach.EndReason).HasColumnType("tinyint").HasConversion<byte?>();
        builder.Property(breach => breach.FirstDay).HasColumnType("date").IsRequired();
        builder.Property(breach => breach.LastDay).HasColumnType("date");
        builder.Property(breach => breach.Min).HasColumnName("MinValue");
        builder.Property(breach => breach.Max).HasColumnName("MaxValue");
        builder.Property(breach => breach.FirstMeasured).HasColumnType("decimal(9,4)");
        builder.Property(breach => breach.LastMeasured).HasColumnType("decimal(9,4)");
        builder.Property(breach => breach.PeakMeasured).HasColumnType("decimal(9,4)");
        builder.Property(breach => breach.PeakDistance).HasColumnType("decimal(9,4)");
        builder.Property(breach => breach.NetAssetValueOnFirstDay).HasColumnType("decimal(18,4)");
        builder.Property(breach => breach.RecordedByName).HasMaxLength(200);
        builder.Property(breach => breach.WithdrawnReason).HasMaxLength(FundLimitBreach.WithdrawnReasonMaxLength);
        builder.Property(breach => breach.WithdrawnByName).HasMaxLength(200);
        builder.Property(breach => breach.RowVersion).IsRowVersion();
        builder.HasIndex(breach => breach.PublicId).IsUnique();
        builder.HasIndex(breach => new { breach.ManagedFundId, breach.Kind, breach.Category })
            .IsUnique()
            .HasFilter("[Source] = 0 AND [Status] = 0");
        builder.HasIndex(breach => new { breach.ManagedFundId, breach.Status, breach.FirstDay });
        builder.HasOne<ManagedFund>()
            .WithMany()
            .HasForeignKey(breach => breach.ManagedFundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(breach => breach.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(breach => breach.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(breach => breach.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(breach => breach.Assessments)
            .WithOne()
            .HasForeignKey(assessment => assessment.FundLimitBreachId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(breach => breach.Assessments)
            .HasField("_assessments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fund limits §6: what the firm says of a limit breach, never changed (script 0114).</summary>
public class FundLimitBreachAssessmentConfiguration : IEntityTypeConfiguration<FundLimitBreachAssessment>
{
    public void Configure(EntityTypeBuilder<FundLimitBreachAssessment> builder)
    {
        builder.ToTable("FundLimitBreachAssessments");
        builder.Property(assessment => assessment.PublicId).IsRequired();
        builder.Property(assessment => assessment.Outcome).HasColumnType("tinyint").HasConversion<byte>().IsRequired();
        builder.Property(assessment => assessment.AwareOn).HasColumnType("date").IsRequired();
        builder.Property(assessment => assessment.Cause).HasMaxLength(FundLimitBreachAssessment.TextMaxLength).IsRequired();
        builder.Property(assessment => assessment.Reason).HasMaxLength(FundLimitBreachAssessment.TextMaxLength).IsRequired();
        builder.Property(assessment => assessment.CorrectionSteps).HasMaxLength(FundLimitBreachAssessment.TextMaxLength);
        builder.Property(assessment => assessment.PreventionSteps).HasMaxLength(FundLimitBreachAssessment.TextMaxLength);
        builder.Property(assessment => assessment.Timeframe).HasMaxLength(FundLimitBreachAssessment.TimeframeMaxLength);
        builder.Property(assessment => assessment.ReportedOn).HasColumnType("date");
        builder.Property(assessment => assessment.AssessedByName).HasMaxLength(200).IsRequired();
        builder.HasIndex(assessment => assessment.PublicId).IsUnique();
        builder.HasIndex(assessment => new { assessment.FundLimitBreachId, assessment.Id });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assessment => assessment.AssessedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(assessment => assessment.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
