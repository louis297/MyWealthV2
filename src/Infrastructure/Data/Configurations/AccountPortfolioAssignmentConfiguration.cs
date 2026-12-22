using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

public class AccountPortfolioAssignmentConfiguration : IEntityTypeConfiguration<AccountPortfolioAssignment>
{
    public void Configure(EntityTypeBuilder<AccountPortfolioAssignment> builder)
    {
        builder.ToTable("AccountPortfolioAssignments");
        builder.Property(assignment => assignment.PublicId).IsRequired();
        builder.Property(assignment => assignment.AssignedBy).HasMaxLength(450).IsRequired();
        builder.Property(assignment => assignment.RemovedBy).HasMaxLength(450);
        builder.Property(assignment => assignment.RemovalKind).HasConversion<byte?>();
        builder.Property(assignment => assignment.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(assignment => assignment.RowVersion).IsRowVersion();
        builder.HasIndex(assignment => assignment.PublicId).IsUnique();
        builder.HasIndex(assignment => assignment.AccountId)
            .IsUnique()
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_AccountPortfolioAssignments_AccountId_Active");
        builder.HasIndex(assignment => assignment.TenantId);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(assignment => assignment.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(assignment => assignment.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Portfolio>()
            .WithMany()
            .HasForeignKey(assignment => assignment.PortfolioId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(assignment => assignment.AdviceLines)
            .WithOne()
            .HasForeignKey(line => line.AssignmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AssignmentAdviceLinks_AccountPortfolioAssignments_TenantId_AssignmentId");
        builder.Navigation(assignment => assignment.AdviceLines)
            .HasField("_adviceLines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Advice-assignments §6: the lines of the advice link of an assignment, each never changed (script 0098).</summary>
public class AssignmentAdviceLinkConfiguration : IEntityTypeConfiguration<AssignmentAdviceLink>
{
    public void Configure(EntityTypeBuilder<AssignmentAdviceLink> builder)
    {
        builder.ToTable("AssignmentAdviceLinks");
        builder.Property(line => line.Note).HasMaxLength(AssignmentAdviceLink.NoteMaxLength);
        builder.Property(line => line.LinkedByName).HasMaxLength(200).IsRequired();
        builder.Property(line => line.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(line => new { line.AssignmentId, line.LinkedAt });
        builder.HasOne<AdviceRecommendation>()
            .WithMany()
            .HasForeignKey(line => line.RecommendationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AssignmentAdviceLinks_AdviceRecommendations_TenantId_RecommendationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(line => line.LinkedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AssignmentAdviceLinks_Users_TenantId_LinkedByUserId");
    }
}
