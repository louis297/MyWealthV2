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
