using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Risk-profiles §6: the versions of the risk questionnaire of a Tenant (script 0095). A row is never updated.</summary>
public class RiskQuestionnaireVersionConfiguration : IEntityTypeConfiguration<RiskQuestionnaireVersion>
{
    public void Configure(EntityTypeBuilder<RiskQuestionnaireVersion> builder)
    {
        builder.ToTable("RiskQuestionnaireVersions");
        builder.Property(version => version.Name).HasMaxLength(RiskQuestionnaireContent.NameMaxLength).IsRequired();
        builder.Property(version => version.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(version => new { version.TenantId, version.Number }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(version => version.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskQuestionnaireVersions_Tenants_TenantId");
        builder.HasMany(version => version.Profiles)
            .WithOne()
            .HasForeignKey(profile => profile.VersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskQuestionnaireProfiles_RiskQuestionnaireVersions_TenantId_VersionId");
        builder.Navigation(version => version.Profiles)
            .HasField("_profiles")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(version => version.Questions)
            .WithOne()
            .HasForeignKey(question => question.VersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskQuestionnaireQuestions_RiskQuestionnaireVersions_TenantId_VersionId");
        builder.Navigation(version => version.Questions)
            .HasField("_questions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Risk-profiles §6: the risk profiles of a version, in order.</summary>
public class RiskQuestionnaireProfileConfiguration : IEntityTypeConfiguration<RiskQuestionnaireProfile>
{
    public void Configure(EntityTypeBuilder<RiskQuestionnaireProfile> builder)
    {
        builder.ToTable("RiskQuestionnaireProfiles");
        builder.Property(profile => profile.Name).HasMaxLength(RiskQuestionnaireContent.ProfileNameMaxLength).IsRequired();
        builder.Property(profile => profile.Description).HasMaxLength(RiskQuestionnaireContent.DescriptionMaxLength);
        builder.HasIndex(profile => new { profile.VersionId, profile.Position }).IsUnique();
        builder.HasIndex(profile => new { profile.VersionId, profile.Name }).IsUnique();
    }
}

/// <summary>Risk-profiles §6: the questions of a version.</summary>
public class RiskQuestionnaireQuestionConfiguration : IEntityTypeConfiguration<RiskQuestionnaireQuestion>
{
    public void Configure(EntityTypeBuilder<RiskQuestionnaireQuestion> builder)
    {
        builder.ToTable("RiskQuestionnaireQuestions");
        builder.Property(question => question.Text).HasMaxLength(RiskQuestionnaireContent.QuestionTextMaxLength).IsRequired();
        builder.HasIndex(question => new { question.VersionId, question.Number }).IsUnique();
        builder.HasMany(question => question.Answers)
            .WithOne()
            .HasForeignKey(answer => answer.QuestionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskQuestionnaireAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId");
        builder.Navigation(question => question.Answers)
            .HasField("_answers")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Risk-profiles §6: the answers of a question, each with a score or a ceiling, or neither.</summary>
public class RiskQuestionnaireAnswerConfiguration : IEntityTypeConfiguration<RiskQuestionnaireAnswer>
{
    public void Configure(EntityTypeBuilder<RiskQuestionnaireAnswer> builder)
    {
        builder.ToTable("RiskQuestionnaireAnswers");
        builder.Property(answer => answer.Text).HasMaxLength(RiskQuestionnaireContent.AnswerTextMaxLength).IsRequired();
        builder.HasIndex(answer => new { answer.QuestionId, answer.Number }).IsUnique();
        builder.HasOne(answer => answer.Ceiling)
            .WithMany()
            .HasForeignKey(answer => answer.CeilingProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskQuestionnaireAnswers_RiskQuestionnaireProfiles_TenantId_CeilingProfileId");
    }
}

/// <summary>Risk-profiles §6: the assessments of a Customer. The names of its profiles are read from the rows of its
/// version.</summary>
public class RiskProfileAssessmentConfiguration : IEntityTypeConfiguration<RiskProfileAssessment>
{
    public void Configure(EntityTypeBuilder<RiskProfileAssessment> builder)
    {
        builder.ToTable("RiskProfileAssessments");
        builder.Property(assessment => assessment.PublicId).IsRequired();
        builder.Property(assessment => assessment.Reason).HasMaxLength(RiskProfileAssessment.TextMaxLength);
        builder.Property(assessment => assessment.Note).HasMaxLength(RiskProfileAssessment.TextMaxLength);
        builder.Property(assessment => assessment.WithdrawalNote).HasMaxLength(RiskProfileAssessment.TextMaxLength);
        builder.Property(assessment => assessment.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(assessment => assessment.RowVersion).IsRowVersion();
        builder.HasIndex(assessment => assessment.PublicId).IsUnique();
        builder.HasIndex(assessment => new { assessment.CustomerId, assessment.StatedOn });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assessment => assessment.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_Users_TenantId_CustomerId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assessment => assessment.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_Users_TenantId_RecordedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assessment => assessment.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_Users_TenantId_WithdrawnByUserId");
        builder.HasOne(assessment => assessment.Version)
            .WithMany()
            .HasForeignKey(assessment => assessment.VersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_RiskQuestionnaireVersions_TenantId_VersionId");
        builder.HasOne(assessment => assessment.ScoreProfile)
            .WithMany()
            .HasForeignKey(assessment => assessment.ScoreProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ScoreProfileId");
        builder.HasOne(assessment => assessment.Ceiling)
            .WithMany()
            .HasForeignKey(assessment => assessment.CeilingProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_CeilingProfileId");
        builder.HasOne(assessment => assessment.WorkedOutProfile)
            .WithMany()
            .HasForeignKey(assessment => assessment.WorkedOutProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_WorkedOutProfileId");
        builder.HasOne(assessment => assessment.Profile)
            .WithMany()
            .HasForeignKey(assessment => assessment.ProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ProfileId");
        builder.HasMany(assessment => assessment.Answers)
            .WithOne()
            .HasForeignKey(answer => answer.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessmentAnswers_RiskProfileAssessments_TenantId_AssessmentId");
        builder.Navigation(assessment => assessment.Answers)
            .HasField("_answers")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Risk-profiles §6: the answer chosen to each question.</summary>
public class RiskProfileAssessmentAnswerConfiguration : IEntityTypeConfiguration<RiskProfileAssessmentAnswer>
{
    public void Configure(EntityTypeBuilder<RiskProfileAssessmentAnswer> builder)
    {
        builder.ToTable("RiskProfileAssessmentAnswers");
        builder.HasKey(answer => new { answer.AssessmentId, answer.QuestionId });
        builder.HasOne(answer => answer.Question)
            .WithMany()
            .HasForeignKey(answer => answer.QuestionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessmentAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId");
        builder.HasOne(answer => answer.Answer)
            .WithMany()
            .HasForeignKey(answer => answer.AnswerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RiskProfileAssessmentAnswers_RiskQuestionnaireAnswers_TenantId_AnswerId");
    }
}
