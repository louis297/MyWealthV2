using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-records §6: at most one record per Customer (script 0082).</summary>
public class DueDiligenceRecordConfiguration : IEntityTypeConfiguration<DueDiligenceRecord>
{
    public void Configure(EntityTypeBuilder<DueDiligenceRecord> builder)
    {
        builder.ToTable("DueDiligenceRecords");
        builder.Ignore(record => record.CustomerParty);
        builder.Ignore(record => record.CurrentSubmission);
        builder.Ignore(record => record.ApprovedSubmission);
        builder.Ignore(record => record.FormerParties);
        builder.Property(record => record.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => record.CustomerId).IsUnique();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(record => record.Submissions)
            .WithOne()
            .HasForeignKey(submission => submission.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissions_DueDiligenceRecords_TenantId_RecordId");
        builder.Navigation(record => record.Submissions)
            .HasField("_submissions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        // Due-diligence-entities R9: a party that was only typed is deleted when the record drops it. The database keeps
        // RESTRICT; the client deletes the orphan.
        builder.HasMany(record => record.Parties)
            .WithOne()
            .HasForeignKey(party => party.RecordId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_DueDiligenceParties_DueDiligenceRecords_TenantId_RecordId");
        builder.Navigation(record => record.Parties)
            .HasField("_parties")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-records §6: the submissions of a record, numbered from 1.</summary>
public class DueDiligenceSubmissionConfiguration : IEntityTypeConfiguration<DueDiligenceSubmission>
{
    public void Configure(EntityTypeBuilder<DueDiligenceSubmission> builder)
    {
        builder.ToTable("DueDiligenceSubmissions");
        builder.Ignore(submission => submission.Relationship);
        builder.Ignore(submission => submission.RiskRating);
        builder.Ignore(submission => submission.Enhanced);
        builder.Ignore(submission => submission.PreparedLevel);
        builder.Ignore(submission => submission.ShownIndicators);
        builder.Property(submission => submission.SourceOfWealth).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(submission => submission.EnhancedReason).HasMaxLength(EnhancedDueDiligence.ReasonMaxLength);
        builder.Property(submission => submission.RiskMitigated).HasMaxLength(1000);
        builder.Property(submission => submission.SubmittedByName).HasMaxLength(200);
        builder.Property(submission => submission.ReturnedByName).HasMaxLength(200);
        builder.Property(submission => submission.ReturnNote).HasMaxLength(DueDiligenceRecord.NoteMaxLength);
        builder.Property(submission => submission.DecidedByName).HasMaxLength(200);
        builder.Property(submission => submission.DecisionNote).HasMaxLength(DueDiligenceRecord.NoteMaxLength);
        builder.Property(submission => submission.RiskRatingName).HasMaxLength(RiskRating.NameMaxLength);
        builder.Property(submission => submission.RiskRatingReason).HasMaxLength(DueDiligenceRecord.ReasonMaxLength);
        builder.Property(submission => submission.AdviserName).HasMaxLength(200);
        builder.Property(submission => submission.Purpose).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(submission => submission.SourceOfFunds).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(submission => submission.ExpectedActivity).HasMaxLength(DueDiligenceRelationship.TextMaxLength);
        builder.Property(submission => submission.ExpectedDepositsAmount).HasColumnType("decimal(18,4)");
        builder.Property(submission => submission.ExpectedDepositsCurrency).HasColumnType("char(3)").IsFixedLength();
        builder.Property(submission => submission.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(submission => new { submission.RecordId, submission.Number }).IsUnique();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(submission => submission.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(submission => submission.Parties)
            .WithOne()
            .HasForeignKey(row => row.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissionParties_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.Navigation(submission => submission.Parties)
            .HasField("_parties")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(submission => submission.Particulars)
            .WithOne()
            .HasForeignKey(particulars => particulars.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligencePersonParticulars_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.Navigation(submission => submission.Particulars)
            .HasField("_particulars")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(submission => submission.EntityParticulars)
            .WithOne()
            .HasForeignKey(particulars => particulars.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceEntityParticulars_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.Navigation(submission => submission.EntityParticulars)
            .HasField("_entityParticulars")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(submission => submission.RestsOn)
            .WithOne()
            .HasForeignKey(row => row.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissionVerifications_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.Navigation(submission => submission.RestsOn)
            .HasField("_restsOn")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(submission => submission.Answers)
            .WithOne()
            .HasForeignKey(row => row.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissionReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.Navigation(submission => submission.Answers)
            .HasField("_answers")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-decision §6: the verifications a submission rests on (script 0084).</summary>
public class DueDiligenceSubmissionVerificationConfiguration : IEntityTypeConfiguration<DueDiligenceSubmissionVerification>
{
    public void Configure(EntityTypeBuilder<DueDiligenceSubmissionVerification> builder)
    {
        builder.ToTable("DueDiligenceSubmissionVerifications");
        builder.HasKey(row => new { row.SubmissionId, row.VerificationId });
        builder.HasOne<IdentityVerification>()
            .WithMany()
            .HasForeignKey(row => row.VerificationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceSubmissionVerifications_DueDiligenceVerifications_TenantId_VerificationId");
    }
}

/// <summary>Due-diligence-decision §6: the restrictions of a Customer (script 0084).</summary>
public class CustomerRestrictionConfiguration : IEntityTypeConfiguration<CustomerRestriction>
{
    public void Configure(EntityTypeBuilder<CustomerRestriction> builder)
    {
        builder.ToTable("CustomerRestrictions");
        builder.Ignore(restriction => restriction.InForce);
        builder.Property(restriction => restriction.PublicId).IsRequired();
        builder.Property(restriction => restriction.Reason).HasMaxLength(CustomerRestriction.ReasonMaxLength).IsRequired();
        builder.Property(restriction => restriction.SetByName).HasMaxLength(200).IsRequired();
        builder.Property(restriction => restriction.LiftedByName).HasMaxLength(200);
        builder.Property(restriction => restriction.LiftNote).HasMaxLength(CustomerRestriction.NoteMaxLength);
        builder.Property(restriction => restriction.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(restriction => restriction.RowVersion).IsRowVersion();
        builder.HasIndex(restriction => restriction.PublicId).IsUnique();
        builder.HasIndex(restriction => restriction.CustomerId).IsUnique().HasFilter("[LiftedAt] IS NULL");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(restriction => restriction.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CustomerRestrictions_Users_TenantId_CustomerId");
    }
}

/// <summary>Due-diligence-file-and-register §6: the ends of a business relationship of a Customer (script 0091).</summary>
public class BusinessRelationshipEndConfiguration : IEntityTypeConfiguration<BusinessRelationshipEnd>
{
    public void Configure(EntityTypeBuilder<BusinessRelationshipEnd> builder)
    {
        builder.ToTable("BusinessRelationshipEnds");
        builder.Ignore(end => end.InForce);
        builder.Property(end => end.PublicId).IsRequired();
        builder.Property(end => end.Note).HasMaxLength(BusinessRelationshipEnd.NoteMaxLength).IsRequired();
        builder.Property(end => end.RecordedByName).HasMaxLength(200).IsRequired();
        builder.Property(end => end.WithdrawnByName).HasMaxLength(200);
        builder.Property(end => end.WithdrawalNote).HasMaxLength(BusinessRelationshipEnd.NoteMaxLength);
        builder.Property(end => end.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(end => end.RowVersion).IsRowVersion();
        builder.HasIndex(end => end.PublicId).IsUnique();
        builder.HasIndex(end => end.CustomerId).IsUnique().HasFilter("[WithdrawnAt] IS NULL");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(end => end.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BusinessRelationshipEnds_Users_TenantId_CustomerId");
    }
}

/// <summary>Due-diligence-file-and-register §6: the records of a file made (script 0091).</summary>
public class DueDiligenceFileExportConfiguration : IEntityTypeConfiguration<DueDiligenceFileExport>
{
    public void Configure(EntityTypeBuilder<DueDiligenceFileExport> builder)
    {
        builder.ToTable("DueDiligenceFileExports");
        builder.Property(export => export.PublicId).IsRequired();
        builder.Property(export => export.MadeByName).HasMaxLength(200).IsRequired();
        builder.Property(export => export.Reason).HasMaxLength(DueDiligenceFileExport.ReasonMaxLength).IsRequired();
        builder.Property(export => export.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(export => export.PublicId).IsUnique();
        builder.HasIndex(export => new { export.CustomerId, export.MadeAt });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(export => export.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceFileExports_Users_TenantId_CustomerId");
        builder.Property(export => export.RelianceFirmName).HasMaxLength(RelianceArrangement.FirmNameMaxLength);
        builder.HasOne<RelianceArrangement>()
            .WithMany()
            .HasForeignKey(export => export.RelianceArrangementId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceFileExports_RelianceArrangements_TenantId_RelianceArrangementId");
    }
}

/// <summary>Due-diligence-records §6: the parties of a record; one of the role Customer.</summary>
public class DueDiligencePartyConfiguration : IEntityTypeConfiguration<DueDiligenceParty>
{
    public void Configure(EntityTypeBuilder<DueDiligenceParty> builder)
    {
        builder.ToTable("DueDiligenceParties");
        builder.Property(party => party.PublicId).IsRequired();
        builder.Property(party => party.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(party => party.PublicId).IsUnique();
    }
}

/// <summary>Due-diligence-records §6: the particulars of a party of the kind Person in a submission.</summary>
public class DueDiligencePersonParticularsConfiguration : IEntityTypeConfiguration<DueDiligencePersonParticulars>
{
    public void Configure(EntityTypeBuilder<DueDiligencePersonParticulars> builder)
    {
        builder.ToTable("DueDiligencePersonParticulars");
        builder.HasKey(particulars => new { particulars.SubmissionId, particulars.PartyId });
        builder.Ignore(particulars => particulars.Person);
        builder.Property(particulars => particulars.FirstName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(particulars => particulars.MiddleNames).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(particulars => particulars.FamilyName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(particulars => particulars.AddressLine1).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine2).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine3).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine4).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressCountry).HasColumnType("char(2)").IsFixedLength();
        builder.HasOne(particulars => particulars.Party)
            .WithMany()
            .HasForeignKey(particulars => particulars.PartyId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_DueDiligencePersonParticulars_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceSubmissionParty>()
            .WithMany()
            .HasForeignKey(particulars => new { particulars.SubmissionId, particulars.PartyId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligencePersonParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId");
    }
}

/// <summary>Due-diligence-entities §6: a party in a submission, with what it is to the Customer (script 0088).</summary>
public class DueDiligenceSubmissionPartyConfiguration : IEntityTypeConfiguration<DueDiligenceSubmissionParty>
{
    public void Configure(EntityTypeBuilder<DueDiligenceSubmissionParty> builder)
    {
        builder.ToTable("DueDiligenceSubmissionParties");
        builder.HasKey(row => new { row.SubmissionId, row.PartyId });
        builder.Ignore(row => row.Standing);
        builder.Property(row => row.Authority).HasMaxLength(500);
        builder.Property(row => row.Note).HasMaxLength(1000);
        builder.HasOne(row => row.Party)
            .WithMany()
            .HasForeignKey(row => row.PartyId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_DueDiligenceSubmissionParties_DueDiligenceParties_TenantId_PartyId");
    }
}

/// <summary>Due-diligence-entities §6: the particulars of a party of the kind Entity in a submission (script 0088).</summary>
public class DueDiligenceEntityParticularsConfiguration : IEntityTypeConfiguration<DueDiligenceEntityParticulars>
{
    public void Configure(EntityTypeBuilder<DueDiligenceEntityParticulars> builder)
    {
        builder.ToTable("DueDiligenceEntityParticulars");
        builder.HasKey(particulars => new { particulars.SubmissionId, particulars.PartyId });
        builder.Ignore(particulars => particulars.Entity);
        builder.Property(particulars => particulars.LegalName).HasMaxLength(200);
        builder.Property(particulars => particulars.LegalForm).HasMaxLength(200);
        builder.Property(particulars => particulars.Country).HasColumnType("char(2)").IsFixedLength();
        builder.Property(particulars => particulars.RegistrationNumber).HasMaxLength(50);
        builder.Property(particulars => particulars.AddressLine1).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine2).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine3).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressLine4).HasMaxLength(Address.LineMaxLength);
        builder.Property(particulars => particulars.AddressCountry).HasColumnType("char(2)").IsFixedLength();
        builder.Property(particulars => particulars.Structure).HasMaxLength(2000);
        builder.Property(particulars => particulars.BeneficiaryClasses).HasMaxLength(2000);
        builder.Property(particulars => particulars.CharitableObjects).HasMaxLength(2000);
        builder.HasOne(particulars => particulars.Party)
            .WithMany()
            .HasForeignKey(particulars => particulars.PartyId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_DueDiligenceEntityParticulars_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceSubmissionParty>()
            .WithMany()
            .HasForeignKey(particulars => new { particulars.SubmissionId, particulars.PartyId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceEntityParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId");
    }
}
