using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Period close §6.1: one record per change of a Tenant's close date (script 0067). No RowVersion: a record
/// never changes. The tenant composite FK to <c>Users</c> exists only in SQL.</summary>
public class CloseDateChangeConfiguration : IEntityTypeConfiguration<CloseDateChange>
{
    public void Configure(EntityTypeBuilder<CloseDateChange> builder)
    {
        builder.ToTable("CloseDateChanges");
        builder.Property(change => change.PublicId).IsRequired();
        builder.Property(change => change.ClosedThroughBefore).HasColumnType("date");
        builder.Property(change => change.ClosedThroughAfter).HasColumnType("date");
        builder.Property(change => change.Note).HasMaxLength(200);
        builder.Property(change => change.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(change => change.PublicId).IsUnique();
        builder.HasIndex(change => new { change.TenantId, change.ChangedAt });
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(change => change.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(change => change.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CloseDateChanges_Users_TenantId_ChangedByUserId");
    }
}
