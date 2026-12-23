using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Advice-disclosure §6: the versions of the disclosure statement of a Tenant (script 0099). A row is never
/// updated.</summary>
public class DisclosureStatementVersionConfiguration : IEntityTypeConfiguration<DisclosureStatementVersion>
{
    public void Configure(EntityTypeBuilder<DisclosureStatementVersion> builder)
    {
        builder.ToTable("DisclosureStatementVersions");
        builder.Property(version => version.ChangeNote).HasMaxLength(DisclosureStatementContent.ChangeNoteMaxLength);
        builder.Property(version => version.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(version => new { version.TenantId, version.Number }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(version => version.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureStatementVersions_Tenants_TenantId");
        builder.HasMany(version => version.Sections)
            .WithOne()
            .HasForeignKey(section => section.VersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureStatementSections_DisclosureStatementVersions_TenantId_VersionId");
        builder.Navigation(version => version.Sections)
            .HasField("_sections")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Advice-disclosure §6: the sections of a version that have a text.</summary>
public class DisclosureStatementSectionConfiguration : IEntityTypeConfiguration<DisclosureStatementSection>
{
    public void Configure(EntityTypeBuilder<DisclosureStatementSection> builder)
    {
        builder.ToTable("DisclosureStatementSections");
        builder.Property(section => section.Section).HasConversion<byte>();
        builder.Property(section => section.Text).HasMaxLength(DisclosureStatementContent.TextMaxLength).IsRequired();
        builder.HasIndex(section => new { section.VersionId, section.Section }).IsUnique();
    }
}

/// <summary>Advice-disclosure §6: the versions of what a firm states about an Adviser (script 0099). A row is never
/// updated.</summary>
public class AdviserStatementVersionConfiguration : IEntityTypeConfiguration<AdviserStatementVersion>
{
    public void Configure(EntityTypeBuilder<AdviserStatementVersion> builder)
    {
        builder.ToTable("AdviserStatementVersions");
        builder.Property(version => version.Reliability).HasMaxLength(AdviserStatementContent.ReliabilityMaxLength);
        builder.Property(version => version.WrittenByName).HasMaxLength(200).IsRequired();
        builder.Property(version => version.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(version => new { version.AdviserId, version.Number }).IsUnique();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(version => version.AdviserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviserStatementVersions_Users_TenantId_AdviserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(version => version.WrittenByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviserStatementVersions_Users_TenantId_WrittenByUserId");
    }
}

/// <summary>Advice-disclosure §6: that a person of the firm gave a Customer disclosure (script 0099).</summary>
public class DisclosureLineConfiguration : IEntityTypeConfiguration<DisclosureLine>
{
    public void Configure(EntityTypeBuilder<DisclosureLine> builder)
    {
        builder.ToTable("DisclosureLines");
        builder.Property(line => line.PublicId).IsRequired();
        builder.Property(line => line.Channel).HasConversion<byte>();
        builder.Property(line => line.AdviserName).HasMaxLength(200);
        builder.Property(line => line.Note).HasMaxLength(DisclosureLineContent.NoteMaxLength);
        builder.Property(line => line.RecordedByName).HasMaxLength(200).IsRequired();
        builder.Property(line => line.AcknowledgedChannel).HasConversion<byte?>();
        builder.Property(line => line.AcknowledgementNote).HasMaxLength(DisclosureLineContent.NoteMaxLength);
        builder.Property(line => line.AcknowledgedByName).HasMaxLength(200);
        builder.Property(line => line.WithdrawnByName).HasMaxLength(200);
        builder.Property(line => line.WithdrawalNote).HasMaxLength(DisclosureLineContent.NoteMaxLength);
        builder.Property(line => line.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(line => line.RowVersion).IsRowVersion();
        builder.HasIndex(line => line.PublicId).IsUnique();
        builder.HasIndex(line => new { line.CustomerId, line.GivenOn });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_Users_TenantId_CustomerId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_Users_TenantId_RecordedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.AcknowledgedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_Users_TenantId_AcknowledgedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.WithdrawnByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_Users_TenantId_WithdrawnByUserId");
        builder.HasOne(line => line.StatementVersion)
            .WithMany()
            .HasForeignKey(line => line.StatementVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_DisclosureStatementVersions_TenantId_StatementVersionId");
        builder.HasOne(line => line.AdviserStatementVersion)
            .WithMany()
            .HasForeignKey(line => line.AdviserStatementVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLines_AdviserStatementVersions_TenantId_AdviserStatementVersionId");
        builder.HasMany(line => line.Sections)
            .WithOne()
            .HasForeignKey(section => section.LineId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DisclosureLineSections_DisclosureLines_TenantId_LineId");
        builder.Navigation(line => line.Sections)
            .HasField("_sections")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Advice-disclosure §6: the sections that a line names.</summary>
public class DisclosureLineSectionConfiguration : IEntityTypeConfiguration<DisclosureLineSection>
{
    public void Configure(EntityTypeBuilder<DisclosureLineSection> builder)
    {
        builder.ToTable("DisclosureLineSections");
        builder.HasKey(section => new { section.LineId, section.Section });
        builder.Property(section => section.Section).HasConversion<byte>();
    }
}
