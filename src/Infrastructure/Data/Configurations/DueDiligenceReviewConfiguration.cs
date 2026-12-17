using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-review §6: a review reason of a record (script 0087).</summary>
public class DueDiligenceReviewReasonConfiguration : IEntityTypeConfiguration<DueDiligenceReviewReason>
{
    public void Configure(EntityTypeBuilder<DueDiligenceReviewReason> builder)
    {
        builder.ToTable("DueDiligenceReviewReasons");
        builder.Property(reason => reason.PublicId).IsRequired();
        builder.HasIndex(reason => reason.PublicId).IsUnique();
        builder.Property(reason => reason.FactKey).HasMaxLength(DueDiligenceReviewReason.FactKeyMaxLength);
        builder.Property(reason => reason.RaisedByName).HasMaxLength(DueDiligenceReviewReason.NameMaxLength);
        builder.Property(reason => reason.Note).HasMaxLength(DueDiligenceRecord.NoteMaxLength);
        builder.Property(reason => reason.DueOn).HasColumnType("date");
        builder.Property(reason => reason.RiskRatingName).HasMaxLength(Domain.DueDiligence.RiskRating.NameMaxLength);
        builder.Property(reason => reason.ClosedByName).HasMaxLength(DueDiligenceReviewReason.NameMaxLength);
        builder.Property(reason => reason.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(reason => reason.RowVersion).IsRowVersion();
        builder.HasIndex(reason => new { reason.RecordId, reason.Kind, reason.FactKey })
            .IsUnique()
            .HasFilter("[FactKey] IS NOT NULL")
            .HasDatabaseName("UX_DueDiligenceReviewReasons_RecordId_Kind_FactKey");
        builder.HasIndex(reason => new { reason.TenantId, reason.Status, reason.RaisedAt });
        builder.HasIndex(reason => new { reason.RecordId, reason.Status });
        builder.HasOne<DueDiligenceRecord>()
            .WithMany()
            .HasForeignKey(reason => reason.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceRecords_TenantId_RecordId");
        builder.HasOne<DueDiligenceSubmission>()
            .WithMany()
            .HasForeignKey(reason => reason.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.HasOne<DueDiligenceSubmission>()
            .WithMany()
            .HasForeignKey(reason => reason.ClosedBySubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_ClosedBySubmissionId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(reason => reason.RaisedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_Users_TenantId_RaisedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(reason => reason.ClosedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_Users_TenantId_ClosedByUserId");
        builder.HasOne<NominatedBankAccount>()
            .WithMany()
            .HasForeignKey(reason => reason.NominatedBankAccountId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_NominatedBankAccounts_TenantId_NominatedBankAccountId");
        builder.HasOne<ScreeningHit>()
            .WithMany()
            .HasForeignKey(reason => reason.HitId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceScreeningHits_TenantId_HitId");
        builder.HasOne<IdentityVerification>()
            .WithMany()
            .HasForeignKey(reason => reason.VerificationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceVerifications_TenantId_VerificationId");
        builder.HasOne<MonitoringAlert>()
            .WithMany()
            .HasForeignKey(reason => reason.AlertId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_MonitoringAlerts_TenantId_AlertId");
        builder.HasOne<RelianceArrangement>()
            .WithMany()
            .HasForeignKey(reason => reason.RelianceArrangementId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_RelianceArrangements_TenantId_RelianceArrangementId");
        builder.HasOne(reason => reason.ClosedByDecision)
            .WithMany()
            .HasForeignKey(reason => reason.ClosedByDecisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewReasons_DueDiligenceNoUpdateDecisions_TenantId_ClosedByDecisionId");
    }
}

/// <summary>Due-diligence-review §6: a no-update decision (script 0087).</summary>
public class NoUpdateDecisionConfiguration : IEntityTypeConfiguration<NoUpdateDecision>
{
    public void Configure(EntityTypeBuilder<NoUpdateDecision> builder)
    {
        builder.ToTable("DueDiligenceNoUpdateDecisions");
        builder.Property(decision => decision.PublicId).IsRequired();
        builder.HasIndex(decision => decision.PublicId).IsUnique();
        builder.Property(decision => decision.DecidedByName).HasMaxLength(DueDiligenceReviewReason.NameMaxLength).IsRequired();
        builder.Property(decision => decision.Note).HasMaxLength(DueDiligenceRecord.NoteMaxLength).IsRequired();
        builder.Property(decision => decision.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(decision => new { decision.RecordId, decision.DecidedAt });
        builder.HasOne<DueDiligenceRecord>()
            .WithMany()
            .HasForeignKey(decision => decision.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceNoUpdateDecisions_DueDiligenceRecords_TenantId_RecordId");
        builder.HasOne<DueDiligenceSubmission>()
            .WithMany()
            .HasForeignKey(decision => decision.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceNoUpdateDecisions_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(decision => decision.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceNoUpdateDecisions_Users_TenantId_DecidedByUserId");
    }
}

/// <summary>Due-diligence-review §6: when the platform last checked a record (script 0087).</summary>
public class DueDiligenceReviewCheckConfiguration : IEntityTypeConfiguration<DueDiligenceReviewCheck>
{
    public void Configure(EntityTypeBuilder<DueDiligenceReviewCheck> builder)
    {
        builder.ToTable("DueDiligenceReviewChecks");
        builder.HasKey(check => check.RecordId);
        builder.Property(check => check.RecordId).ValueGeneratedNever();
        builder.HasOne<DueDiligenceRecord>()
            .WithOne()
            .HasForeignKey<DueDiligenceReviewCheck>(check => check.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceReviewChecks_DueDiligenceRecords_TenantId_RecordId");
    }
}

/// <summary>Due-diligence-review §6: the reasons a submission answers (script 0087).</summary>
public class DueDiligenceSubmissionReviewReasonConfiguration : IEntityTypeConfiguration<DueDiligenceSubmissionReviewReason>
{
    public void Configure(EntityTypeBuilder<DueDiligenceSubmissionReviewReason> builder)
    {
        builder.ToTable("DueDiligenceSubmissionReviewReasons");
        builder.HasKey(row => new { row.SubmissionId, row.ReasonId });
        builder.HasIndex(row => row.ReasonId);
        builder.HasOne<DueDiligenceReviewReason>()
            .WithMany()
            .HasForeignKey(row => row.ReasonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissionReviewReasons_DueDiligenceReviewReasons_TenantId_ReasonId");
    }
}
