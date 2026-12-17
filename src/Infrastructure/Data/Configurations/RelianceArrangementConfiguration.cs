using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-reliance §6: the reliance arrangements of a Tenant (script 0093).</summary>
public class RelianceArrangementConfiguration : IEntityTypeConfiguration<RelianceArrangement>
{
    public void Configure(EntityTypeBuilder<RelianceArrangement> builder)
    {
        builder.ToTable("RelianceArrangements");
        builder.Ignore(arrangement => arrangement.InForce);
        builder.Ignore(arrangement => arrangement.Status);
        builder.Property(arrangement => arrangement.PublicId).IsRequired();
        builder.Property(arrangement => arrangement.FirmName).HasMaxLength(RelianceArrangement.FirmNameMaxLength).IsRequired();
        builder.Property(arrangement => arrangement.Country).HasColumnType("char(2)").IsRequired();
        builder.Property(arrangement => arrangement.Registration).HasMaxLength(RelianceArrangement.RegistrationMaxLength);
        builder.Property(arrangement => arrangement.Note).HasMaxLength(RelianceArrangement.NoteMaxLength);
        builder.Property(arrangement => arrangement.CreatedByName).HasMaxLength(RelianceArrangement.NameMaxLength).IsRequired();
        builder.Property(arrangement => arrangement.EndedByName).HasMaxLength(RelianceArrangement.NameMaxLength);
        builder.Property(arrangement => arrangement.EndNote).HasMaxLength(RelianceArrangement.EndNoteMaxLength);
        builder.Property(arrangement => arrangement.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(arrangement => arrangement.RowVersion).IsRowVersion();
        builder.HasIndex(arrangement => arrangement.PublicId).IsUnique();
        builder.HasIndex(arrangement => new { arrangement.TenantId, arrangement.Direction, arrangement.FirmName });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(arrangement => arrangement.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RelianceArrangements_Users_TenantId_CreatedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(arrangement => arrangement.EndedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RelianceArrangements_Users_TenantId_EndedByUserId");
    }
}
