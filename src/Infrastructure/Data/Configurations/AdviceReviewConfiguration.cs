using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Advice-review §6: an advice review reason of a Customer (script 0102).</summary>
public class AdviceReviewReasonConfiguration : IEntityTypeConfiguration<AdviceReviewReason>
{
    public void Configure(EntityTypeBuilder<AdviceReviewReason> builder)
    {
        builder.ToTable("AdviceReviewReasons");
        builder.Property(reason => reason.PublicId).IsRequired();
        builder.HasIndex(reason => reason.PublicId).IsUnique();
        builder.Property(reason => reason.Kind).HasConversion<byte>();
        builder.Property(reason => reason.Status).HasConversion<byte>();
        builder.Property(reason => reason.ClosedHow).HasConversion<byte?>();
        builder.Property(reason => reason.FactKey).HasMaxLength(AdviceReviewReason.FactKeyMaxLength);
        builder.Property(reason => reason.RaisedByName).HasMaxLength(AdviceReviewReason.NameMaxLength);
        builder.Property(reason => reason.Note).HasMaxLength(AdviceReviewReason.NoteMaxLength);
        builder.Property(reason => reason.ClosedBy).HasMaxLength(AdviceReviewReason.ClosedByMaxLength);
        builder.Property(reason => reason.ClosedByName).HasMaxLength(AdviceReviewReason.NameMaxLength);
        builder.Property(reason => reason.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(reason => reason.RowVersion).IsRowVersion();
        builder.HasIndex(reason => new { reason.CustomerId, reason.Kind, reason.FactKey })
            .IsUnique()
            .HasFilter("[FactKey] IS NOT NULL")
            .HasDatabaseName("UX_AdviceReviewReasons_CustomerId_Kind_FactKey");
        builder.HasIndex(reason => new { reason.TenantId, reason.Status, reason.RaisedAt });
        builder.HasIndex(reason => new { reason.CustomerId, reason.Status });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(reason => reason.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_Users_TenantId_CustomerId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(reason => reason.RaisedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_Users_TenantId_RaisedByUserId");
        builder.HasOne<AdviceRecord>()
            .WithMany()
            .HasForeignKey(reason => reason.AdviceRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_AdviceRecords_TenantId_AdviceRecordId");
        builder.HasOne<AccountPortfolioAssignment>()
            .WithMany()
            .HasForeignKey(reason => reason.AssignmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_AccountPortfolioAssignments_TenantId_AssignmentId");
        builder.HasOne<AdviceRecord>()
            .WithMany()
            .HasForeignKey(reason => reason.ClosedByAdviceRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_AdviceRecords_TenantId_ClosedByAdviceRecordId");
        builder.HasOne(reason => reason.ClosedByDecision)
            .WithMany()
            .HasForeignKey(reason => reason.ClosedByDecisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewReasons_AdviceReviewDecisions_TenantId_ClosedByDecisionId");
    }
}

/// <summary>Advice-review §6: a no-new-advice decision (script 0102).</summary>
public class NoNewAdviceDecisionConfiguration : IEntityTypeConfiguration<NoNewAdviceDecision>
{
    public void Configure(EntityTypeBuilder<NoNewAdviceDecision> builder)
    {
        builder.ToTable("AdviceReviewDecisions");
        builder.Property(decision => decision.PublicId).IsRequired();
        builder.HasIndex(decision => decision.PublicId).IsUnique();
        builder.Property(decision => decision.DecidedByName).HasMaxLength(AdviceReviewReason.NameMaxLength).IsRequired();
        builder.Property(decision => decision.Note).HasMaxLength(NoNewAdviceDecision.NoteMaxLength).IsRequired();
        builder.Property(decision => decision.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(decision => new { decision.CustomerId, decision.DecidedAt });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(decision => decision.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewDecisions_Users_TenantId_CustomerId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(decision => decision.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewDecisions_Users_TenantId_DecidedByUserId");
        builder.HasOne<FactFindVersion>()
            .WithMany()
            .HasForeignKey(decision => decision.FactFindVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewDecisions_FactFindVersions_TenantId_FactFindVersionId");
        builder.HasOne<RiskProfileAssessment>()
            .WithMany()
            .HasForeignKey(decision => decision.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewDecisions_RiskProfileAssessments_TenantId_AssessmentId");
    }
}

/// <summary>Advice-review §6: when the platform last looked at the advice of a Customer (script 0102).</summary>
public class AdviceReviewCheckConfiguration : IEntityTypeConfiguration<AdviceReviewCheck>
{
    public void Configure(EntityTypeBuilder<AdviceReviewCheck> builder)
    {
        builder.ToTable("AdviceReviewChecks");
        builder.HasKey(check => check.CustomerId);
        builder.Property(check => check.CustomerId).ValueGeneratedNever();
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<AdviceReviewCheck>(check => check.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceReviewChecks_Users_TenantId_CustomerId");
    }
}
