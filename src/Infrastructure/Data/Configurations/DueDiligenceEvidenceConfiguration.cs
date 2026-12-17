using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-evidence §6: the identity documents of a party (script 0083).</summary>
public class IdentityDocumentConfiguration : IEntityTypeConfiguration<IdentityDocument>
{
    public void Configure(EntityTypeBuilder<IdentityDocument> builder)
    {
        builder.ToTable("DueDiligenceDocuments");
        builder.Ignore(document => document.Certification);
        builder.Ignore(document => document.Copies);
        builder.Ignore(document => document.IsRemoved);
        builder.Ignore(document => document.Group);
        builder.Property(document => document.PublicId).IsRequired();
        builder.HasIndex(document => document.PublicId).IsUnique();
        builder.Property(document => document.Description).HasMaxLength(IdentityDocument.DescriptionMaxLength);
        builder.Property(document => document.IssuingCountry).HasColumnType("char(2)").IsFixedLength();
        builder.Property(document => document.Number).HasMaxLength(IdentityDocument.NumberMaxLength);
        builder.Property(document => document.NumberNormalized).HasMaxLength(IdentityDocument.NumberMaxLength);
        builder.Property(document => document.CertifierName).HasMaxLength(DocumentCertification.CertifierNameMaxLength);
        builder.Property(document => document.CertifierCapacity).HasMaxLength(DocumentCertification.CapacityMaxLength);
        builder.Property(document => document.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(document => document.RowVersion).IsRowVersion();
        builder.HasOne<DueDiligenceParty>()
            .WithMany()
            .HasForeignKey(document => document.PartyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocuments_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(document => document.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocuments_Users_TenantId_RecordedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(document => document.RemovedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocuments_Users_TenantId_RemovedByUserId");
        builder.HasMany(document => document.Files)
            .WithOne()
            .HasForeignKey(file => file.DocumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentFiles_DueDiligenceDocuments_TenantId_DocumentId");
        builder.Navigation(document => document.Files)
            .HasField("_files")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-evidence §6: the copies of an identity document.</summary>
public class IdentityDocumentFileConfiguration : IEntityTypeConfiguration<IdentityDocumentFile>
{
    public void Configure(EntityTypeBuilder<IdentityDocumentFile> builder)
    {
        builder.ToTable("DueDiligenceDocumentFiles");
        builder.Ignore(file => file.IsRemoved);
        builder.Property(file => file.PublicId).IsRequired();
        builder.HasIndex(file => file.PublicId).IsUnique();
        builder.Property(file => file.ContentType).HasColumnType("varchar(20)").IsRequired();
        builder.Property(file => file.Sha256).HasColumnType("binary(32)").IsFixedLength().IsRequired();
        builder.Property(file => file.StorageKey).HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(file => file.StorageKey).IsUnique();
        builder.Property(file => file.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(file => file.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentFiles_Users_TenantId_UploadedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(file => file.RemovedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentFiles_Users_TenantId_RemovedByUserId");
    }
}

/// <summary>Due-diligence-evidence §6: the verifications of a party.</summary>
public class IdentityVerificationConfiguration : IEntityTypeConfiguration<IdentityVerification>
{
    public void Configure(EntityTypeBuilder<IdentityVerification> builder)
    {
        builder.ToTable("DueDiligenceVerifications");
        builder.Ignore(verification => verification.IsInForce);
        builder.Ignore(verification => verification.Verifies);
        builder.Ignore(verification => verification.VerifiedAddress);
        builder.Property(verification => verification.AddressLine1).HasMaxLength(Address.LineMaxLength);
        builder.Property(verification => verification.AddressLine2).HasMaxLength(Address.LineMaxLength);
        builder.Property(verification => verification.AddressLine3).HasMaxLength(Address.LineMaxLength);
        builder.Property(verification => verification.AddressLine4).HasMaxLength(Address.LineMaxLength);
        builder.Property(verification => verification.AddressCountry).HasColumnType("char(2)").IsFixedLength();
        builder.Property(verification => verification.SourceOfWealth).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(verification => verification.SourceOfFunds).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(verification => verification.LegalName).HasMaxLength(200);
        builder.Property(verification => verification.RegistrationNumber).HasMaxLength(50);
        builder.Property(verification => verification.LegalForm).HasMaxLength(200);
        builder.Property(verification => verification.Country).HasColumnType("char(2)").IsFixedLength();
        builder.Property(verification => verification.Structure).HasMaxLength(2000);
        builder.Property(verification => verification.Authority).HasMaxLength(500);
        builder.Property(verification => verification.PublicId).IsRequired();
        builder.HasIndex(verification => verification.PublicId).IsUnique();
        builder.Property(verification => verification.FirstName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(verification => verification.MiddleNames).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(verification => verification.FamilyName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(verification => verification.Source).HasMaxLength(IdentityVerification.SourceMaxLength);
        builder.Property(verification => verification.SourceReference).HasMaxLength(IdentityVerification.SourceReferenceMaxLength);
        builder.Property(verification => verification.Note).HasMaxLength(IdentityVerification.NoteMaxLength);
        builder.Property(verification => verification.VerifiedByName).HasMaxLength(200).IsRequired();
        builder.Property(verification => verification.WithdrawalReason).HasMaxLength(IdentityVerification.ReasonMaxLength);
        builder.Property(verification => verification.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(verification => verification.RowVersion).IsRowVersion();
        // Due-diligence-identity-checks §6.1: the link, its completion and the receipt of a first payment.
        builder.Ignore(verification => verification.Link);
        builder.Property(verification => verification.LinkNote).HasMaxLength(VerificationLink.NoteMaxLength);
        builder.Property(verification => verification.LinkCompletedByName).HasMaxLength(200);
        builder.Property(verification => verification.LinkCompletionNote).HasMaxLength(VerificationLink.NoteMaxLength);
        builder.Property(verification => verification.LinkReceiptPayerName).HasMaxLength(140);
        builder.Property(verification => verification.LinkReceiptPayerAccount).HasMaxLength(40);
        builder.Property(verification => verification.RelianceFirmName).HasMaxLength(RelianceArrangement.FirmNameMaxLength);
        builder.Ignore(verification => verification.RecordsState);
        builder.Property(verification => verification.RecordsRequestedByName).HasMaxLength(200);
        builder.Property(verification => verification.RecordsReceivedByName).HasMaxLength(200);
        builder.Property(verification => verification.RecordsNote).HasMaxLength(IdentityVerification.NoteMaxLength);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(verification => verification.RecordsRequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Users_TenantId_RecordsRequestedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(verification => verification.RecordsReceivedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Users_TenantId_RecordsReceivedByUserId");
        builder.HasOne<RelianceArrangement>()
            .WithMany()
            .HasForeignKey(verification => verification.RelianceArrangementId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_RelianceArrangements_TenantId_RelianceArrangementId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(verification => verification.LinkCompletedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Users_TenantId_LinkCompletedByUserId");
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(verification => verification.LinkReceiptTransactionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Transactions_TenantId_LinkReceiptTransactionId");
        builder.HasOne<DueDiligenceParty>()
            .WithMany()
            .HasForeignKey(verification => verification.PartyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceSubmissionParty>()
            .WithMany()
            .HasForeignKey(verification => new { verification.SubmissionId, verification.PartyId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_DueDiligenceSubmissionParties_SubmissionId_PartyId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(verification => verification.VerifiedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Users_TenantId_VerifiedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(verification => verification.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerifications_Users_TenantId_WithdrawnByUserId");
        builder.HasMany(verification => verification.Documents)
            .WithOne()
            .HasForeignKey(document => document.VerificationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerificationDocuments_DueDiligenceVerifications_TenantId_VerificationId");
        builder.Navigation(verification => verification.Documents)
            .HasField("_documents")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(verification => verification.IdentityChecks)
            .WithOne()
            .HasForeignKey(check => check.VerificationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerificationIdentityChecks_DueDiligenceVerifications_TenantId_VerificationId");
        builder.Navigation(verification => verification.IdentityChecks)
            .HasField("_identityChecks")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-identity-checks §6.1: the identity checks a verification rests on (script 0089).</summary>
public class IdentityVerificationIdentityCheckConfiguration : IEntityTypeConfiguration<IdentityVerificationIdentityCheck>
{
    public void Configure(EntityTypeBuilder<IdentityVerificationIdentityCheck> builder)
    {
        builder.ToTable("DueDiligenceVerificationIdentityChecks");
        builder.HasKey(check => new { check.VerificationId, check.IdentityCheckId });
        builder.HasIndex(check => check.IdentityCheckId);
        builder.HasOne<DueDiligenceIdentityCheck>()
            .WithMany()
            .HasForeignKey(check => check.IdentityCheckId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerificationIdentityChecks_DueDiligenceIdentityChecks_TenantId_IdentityCheckId");
    }
}

/// <summary>Due-diligence-evidence §6: the documents a verification rests on.</summary>
public class IdentityVerificationDocumentConfiguration : IEntityTypeConfiguration<IdentityVerificationDocument>
{
    public void Configure(EntityTypeBuilder<IdentityVerificationDocument> builder)
    {
        builder.ToTable("DueDiligenceVerificationDocuments");
        builder.HasKey(document => new { document.VerificationId, document.DocumentId });
        builder.HasIndex(document => document.DocumentId);
        builder.HasOne<IdentityDocument>()
            .WithMany()
            .HasForeignKey(document => document.DocumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceVerificationDocuments_DueDiligenceDocuments_TenantId_DocumentId");
    }
}

/// <summary>Due-diligence-evidence §6: each read of a full document number or of a copy.</summary>
public class DocumentReadConfiguration : IEntityTypeConfiguration<DocumentRead>
{
    public void Configure(EntityTypeBuilder<DocumentRead> builder)
    {
        builder.ToTable("DueDiligenceDocumentReads");
        builder.HasIndex(read => new { read.DocumentId, read.ReadAt });
        builder.HasOne<IdentityDocument>()
            .WithMany()
            .HasForeignKey(read => read.DocumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentReads_DueDiligenceDocuments_TenantId_DocumentId");
        builder.HasOne<IdentityDocumentFile>()
            .WithMany()
            .HasForeignKey(read => read.FileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentReads_DueDiligenceDocumentFiles_TenantId_FileId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(read => read.ReadByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceDocumentReads_Users_TenantId_ReadByUserId");
    }
}
