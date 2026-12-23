using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Advice-records §6: the advice records of a Customer (script 0097). The database keeps RESTRICT; the client deletes
/// the recommendations that a save writes again and those of a record that is discarded.</summary>
public class AdviceRecordConfiguration : IEntityTypeConfiguration<AdviceRecord>
{
    public void Configure(EntityTypeBuilder<AdviceRecord> builder)
    {
        builder.ToTable("AdviceRecords");
        builder.Property(record => record.PublicId).IsRequired();
        builder.Property(record => record.Status).HasConversion<byte>();
        builder.Property(record => record.Title).HasMaxLength(AdviceRecordContent.TitleMaxLength).IsRequired();
        builder.Property(record => record.ScopeText).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(record => record.ScopeLimits).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(record => record.ChangeFromEarlier).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(record => record.OtherAdvice).HasMaxLength(AdviceRecordContent.OtherAdviceMaxLength);
        builder.Property(record => record.Conflicts).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(record => record.ExtraCare).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(record => record.GivenChannel).HasConversion<byte?>();
        builder.Property(record => record.DisclosureState).HasConversion<byte?>();
        builder.Property(record => record.GivenByName).HasMaxLength(200);
        builder.Property(record => record.AdviserName).HasMaxLength(200);
        builder.Property(record => record.ProfileName).HasMaxLength(RiskQuestionnaireContent.ProfileNameMaxLength);
        builder.Property(record => record.ProfileDescription).HasMaxLength(RiskQuestionnaireContent.DescriptionMaxLength);
        builder.Property(record => record.WithdrawnByName).HasMaxLength(200);
        builder.Property(record => record.WithdrawalNote).HasMaxLength(AdviceRecord.WithdrawalNoteMaxLength);
        builder.Property(record => record.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => record.PublicId).IsUnique();
        builder.HasIndex(record => new { record.CustomerId, record.Status });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_Users_TenantId_CustomerId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_Users_TenantId_UpdatedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.GivenByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_Users_TenantId_GivenByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.AdviserUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_Users_TenantId_AdviserUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_Users_TenantId_WithdrawnByUserId");
        builder.HasOne<FactFindVersion>()
            .WithMany()
            .HasForeignKey(record => record.FactFindVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_FactFindVersions_TenantId_FactFindVersionId");
        builder.HasOne<RiskProfileAssessment>()
            .WithMany()
            .HasForeignKey(record => record.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_RiskProfileAssessments_TenantId_AssessmentId");
        builder.HasOne<AdviceRecord>()
            .WithMany()
            .HasForeignKey(record => record.ReplacesAdviceRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecords_AdviceRecords_TenantId_ReplacesAdviceRecordId");
        builder.HasMany(record => record.Recommendations)
            .WithOne()
            .HasForeignKey(recommendation => recommendation.AdviceRecordId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_AdviceRecommendations_AdviceRecords_TenantId_AdviceRecordId");
        builder.Navigation(record => record.Recommendations)
            .HasField("_recommendations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(record => record.Projections)
            .HasField("_projections")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(record => record.Decisions)
            .WithOne()
            .HasForeignKey(line => line.AdviceRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceDecisions_AdviceRecords_TenantId_AdviceRecordId");
        builder.Navigation(record => record.Decisions)
            .HasField("_decisions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Advice-records §6: the recommendations of a record. The unique indexes are named here so that a save deletes a row
/// before it inserts the one that takes its place.</summary>
public class AdviceRecommendationConfiguration : IEntityTypeConfiguration<AdviceRecommendation>
{
    public void Configure(EntityTypeBuilder<AdviceRecommendation> builder)
    {
        builder.ToTable("AdviceRecommendations");
        builder.Property(row => row.PublicId).IsRequired();
        builder.Property(row => row.Action).HasConversion<byte>();
        builder.Property(row => row.Reasons).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.Benefits).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.Risks).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.Alternatives).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.WhatChanges).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.DepartureReason).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(row => row.ProfileMatch).HasConversion<byte?>();
        builder.Property(row => row.HeldPortfolioName).HasMaxLength(200);
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(row => row.PublicId).IsUnique();
        builder.HasIndex(row => new { row.AdviceRecordId, row.Position }).IsUnique();
        builder.HasIndex(row => new { row.AdviceRecordId, row.AccountId }).IsUnique().HasFilter("[AccountId] IS NOT NULL");
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(row => row.AccountId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecommendations_Accounts_TenantId_AccountId");
        builder.HasOne<Portfolio>()
            .WithMany()
            .HasForeignKey(row => row.PortfolioId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecommendations_Portfolios_TenantId_PortfolioId");
        builder.HasOne<Portfolio>()
            .WithMany()
            .HasForeignKey(row => row.HeldPortfolioId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecommendations_Portfolios_TenantId_HeldPortfolioId");
        builder.HasMany(row => row.Goals)
            .WithOne()
            .HasForeignKey(goal => goal.RecommendationId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_AdviceRecommendationGoals_AdviceRecommendations_TenantId_RecommendationId");
        builder.Navigation(row => row.Goals)
            .HasField("_goals")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Advice-records §6: the goals a recommendation serves.</summary>
public class AdviceRecommendationGoalConfiguration : IEntityTypeConfiguration<AdviceRecommendationGoal>
{
    public void Configure(EntityTypeBuilder<AdviceRecommendationGoal> builder)
    {
        builder.ToTable("AdviceRecommendationGoals");
        builder.HasKey(goal => new { goal.RecommendationId, goal.GoalId });
        builder.HasOne<FactFindGoal>()
            .WithMany()
            .HasForeignKey(goal => goal.GoalId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceRecommendationGoals_FactFindGoals_TenantId_GoalId");
    }
}

/// <summary>Advice-records §6: the decisions on a given record, each a line that never changes.</summary>
public class AdviceDecisionConfiguration : IEntityTypeConfiguration<AdviceDecision>
{
    public void Configure(EntityTypeBuilder<AdviceDecision> builder)
    {
        builder.ToTable("AdviceDecisions");
        builder.Property(line => line.Outcome).HasConversion<byte>();
        builder.Property(line => line.Channel).HasConversion<byte>();
        builder.Property(line => line.Understanding).HasMaxLength(AdviceRecordContent.TextMaxLength).IsRequired();
        builder.Property(line => line.Note).HasMaxLength(AdviceRecordContent.TextMaxLength);
        builder.Property(line => line.RecordedByName).HasMaxLength(200).IsRequired();
        builder.Property(line => line.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(line => new { line.AdviceRecordId, line.RecordedAt });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceDecisions_Users_TenantId_RecordedByUserId");
    }
}
