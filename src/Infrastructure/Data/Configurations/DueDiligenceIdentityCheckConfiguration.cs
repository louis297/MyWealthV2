using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-identity-checks §6.1: the last send of an identity check connection, one row per connection
/// (script 0089).</summary>
public class IdentityCheckConnectionStateConfiguration : IEntityTypeConfiguration<IdentityCheckConnectionState>
{
    public void Configure(EntityTypeBuilder<IdentityCheckConnectionState> builder)
    {
        builder.ToTable("IdentityCheckConnectionStates");
        builder.HasKey(state => state.Connection);
        builder.Property(state => state.Connection).HasMaxLength(IdentityCheckConnectionState.ConnectionMaxLength);
    }
}

/// <summary>Due-diligence-identity-checks §6.1: an identity check of a party, with its results (script 0089).</summary>
public class DueDiligenceIdentityCheckConfiguration : IEntityTypeConfiguration<DueDiligenceIdentityCheck>
{
    public void Configure(EntityTypeBuilder<DueDiligenceIdentityCheck> builder)
    {
        builder.ToTable("DueDiligenceIdentityChecks");
        builder.Ignore(check => check.Particulars);
        builder.Ignore(check => check.Consent);
        builder.Property(check => check.PublicId).IsRequired();
        builder.HasIndex(check => check.PublicId).IsUnique();
        builder.Property(check => check.FirstName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(check => check.MiddleNames).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(check => check.FamilyName).HasMaxLength(PersonParticulars.NameMaxLength).IsRequired();
        builder.Property(check => check.ConsentHow).HasMaxLength(IdentityCheckConsent.HowMaxLength).IsRequired();
        builder.Property(check => check.Connection).HasMaxLength(DueDiligenceIdentityCheck.ConnectionMaxLength).IsRequired();
        builder.Property(check => check.ProviderCountry).HasColumnType("char(2)").IsFixedLength().IsRequired();
        builder.Property(check => check.RequestedByName).HasMaxLength(DueDiligenceIdentityCheck.NameMaxLength).IsRequired();
        builder.Property(check => check.CancelledByName).HasMaxLength(DueDiligenceIdentityCheck.NameMaxLength);
        builder.Property(check => check.Reference).HasMaxLength(DueDiligenceIdentityCheck.ReferenceMaxLength);
        builder.Property(check => check.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(check => check.RowVersion).IsRowVersion();
        builder.HasIndex(check => new { check.Connection, check.Status, check.RequestedAt });
        builder.HasIndex(check => new { check.PartyId, check.RequestedAt });
        builder.HasIndex(check => check.DocumentId);
        builder.HasOne<DueDiligenceRecord>()
            .WithMany()
            .HasForeignKey(check => check.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_DueDiligenceRecords_TenantId_RecordId");
        builder.HasOne<DueDiligenceParty>()
            .WithMany()
            .HasForeignKey(check => check.PartyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceSubmission>()
            .WithMany()
            .HasForeignKey(check => check.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.HasOne<IdentityDocument>()
            .WithMany()
            .HasForeignKey(check => check.DocumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_DueDiligenceDocuments_TenantId_DocumentId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(check => check.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_Users_TenantId_RequestedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(check => check.CancelledByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityChecks_Users_TenantId_CancelledByUserId");
        builder.HasMany(check => check.Results)
            .WithOne()
            .HasForeignKey(result => result.IdentityCheckId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceIdentityCheckResults_DueDiligenceIdentityChecks_TenantId_IdentityCheckId");
        builder.Navigation(check => check.Results).HasField("_results").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-identity-checks §6.1: one result of an answer (script 0089).</summary>
public class IdentityCheckResultConfiguration : IEntityTypeConfiguration<IdentityCheckResult>
{
    public void Configure(EntityTypeBuilder<IdentityCheckResult> builder)
    {
        builder.ToTable("DueDiligenceIdentityCheckResults");
        builder.HasKey(result => new { result.IdentityCheckId, result.Position });
        builder.Ignore(result => result.Finding);
        builder.Property(result => result.Position).ValueGeneratedNever();
        builder.Property(result => result.Source).HasMaxLength(DueDiligenceIdentityCheck.NameMaxLength).IsRequired();
        builder.Property(result => result.Name).HasColumnName("NameOutcome");
        builder.Property(result => result.DateOfBirth).HasColumnName("DateOfBirthOutcome");
        builder.Property(result => result.Document).HasColumnName("DocumentOutcome");
        builder.Property(result => result.Detail).HasMaxLength(500);
        builder.HasIndex(result => new { result.IdentityCheckId, result.Source }).IsUnique();
    }
}
