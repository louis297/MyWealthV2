using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.FactFinds;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Fact-finds §6: at most one fact find per Customer (script 0094).</summary>
public class FactFindConfiguration : IEntityTypeConfiguration<FactFind>
{
    public void Configure(EntityTypeBuilder<FactFind> builder)
    {
        builder.ToTable("FactFinds");
        builder.Ignore(factFind => factFind.WorkingVersion);
        builder.Property(factFind => factFind.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(factFind => factFind.RowVersion).IsRowVersion();
        builder.HasIndex(factFind => factFind.CustomerId).IsUnique();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(factFind => factFind.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FactFinds_Users_TenantId_CustomerId");
        builder.HasMany(factFind => factFind.Versions)
            .WithOne()
            .HasForeignKey(version => version.FactFindId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FactFindVersions_FactFinds_TenantId_FactFindId");
        builder.Navigation(factFind => factFind.Versions)
            .HasField("_versions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        // R17: a goal that no version names any more is deleted. The database keeps RESTRICT; the client deletes the orphan.
        builder.HasMany(factFind => factFind.Goals)
            .WithOne()
            .HasForeignKey(goal => goal.FactFindId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_FactFindGoals_FactFinds_TenantId_FactFindId");
        builder.Navigation(factFind => factFind.Goals)
            .HasField("_goals")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fact-finds §6: the versions of a fact find, numbered from 1. A line and a goal statement that a write leaves out
/// are deleted by the client.</summary>
public class FactFindVersionConfiguration : IEntityTypeConfiguration<FactFindVersion>
{
    public void Configure(EntityTypeBuilder<FactFindVersion> builder)
    {
        builder.ToTable("FactFindVersions");
        builder.Ignore(version => version.SavingsPerYear);
        builder.Property(version => version.SavingsPerYearAmount).HasColumnType("decimal(18,4)");
        builder.Property(version => version.SavingsPerYearCurrency).HasColumnType("char(3)").IsFixedLength();
        builder.Property(version => version.SituationNote).HasMaxLength(FactFindContent.TextMaxLength);
        builder.Property(version => version.Needs).HasMaxLength(FactFindContent.TextMaxLength);
        builder.Property(version => version.Experience).HasMaxLength(FactFindContent.TextMaxLength);
        builder.Property(version => version.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(version => new { version.FactFindId, version.Number }).IsUnique();
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(version => version.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_FactFindVersions_Users_TenantId_UpdatedByUserId");
        builder.HasMany(version => version.Lines)
            .WithOne()
            .HasForeignKey(line => line.VersionId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_FactFindLines_FactFindVersions_TenantId_VersionId");
        builder.Navigation(version => version.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(version => version.Goals)
            .WithOne()
            .HasForeignKey(statement => statement.VersionId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_FactFindVersionGoals_FactFindVersions_TenantId_VersionId");
        builder.Navigation(version => version.Goals)
            .HasField("_goals")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Fact-finds §6: the lines of the financial situation of a version.</summary>
public class FactFindLineConfiguration : IEntityTypeConfiguration<FactFindLine>
{
    public void Configure(EntityTypeBuilder<FactFindLine> builder)
    {
        builder.ToTable("FactFindLines");
        builder.Ignore(line => line.Amount);
        builder.Property(line => line.Name).HasMaxLength(FactFindContent.NameMaxLength).IsRequired();
        builder.Property(line => line.AmountValue).HasColumnName("Amount").HasColumnType("decimal(18,4)");
        builder.Property(line => line.Currency).HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.HasIndex(line => new { line.VersionId, line.Position }).IsUnique();
    }
}

/// <summary>Fact-finds §6: the goals of a fact find.</summary>
public class FactFindGoalConfiguration : IEntityTypeConfiguration<FactFindGoal>
{
    public void Configure(EntityTypeBuilder<FactFindGoal> builder)
    {
        builder.ToTable("FactFindGoals");
        builder.Property(goal => goal.PublicId).IsRequired();
        builder.Property(goal => goal.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(goal => goal.PublicId).IsUnique();
    }
}

/// <summary>Fact-finds §6: what a version says of each goal.</summary>
public class FactFindGoalStatementConfiguration : IEntityTypeConfiguration<FactFindGoalStatement>
{
    public void Configure(EntityTypeBuilder<FactFindGoalStatement> builder)
    {
        builder.ToTable("FactFindVersionGoals");
        builder.HasKey(statement => new { statement.VersionId, statement.GoalId });
        builder.Ignore(statement => statement.Amount);
        builder.Property(statement => statement.Name).HasMaxLength(FactFindContent.NameMaxLength).IsRequired();
        builder.Property(statement => statement.AmountValue).HasColumnName("Amount").HasColumnType("decimal(18,4)");
        builder.Property(statement => statement.Currency).HasColumnType("char(3)").IsFixedLength();
        builder.HasIndex(statement => new { statement.VersionId, statement.Position }).IsUnique();
        builder.HasOne(statement => statement.Goal)
            .WithMany()
            .HasForeignKey(statement => statement.GoalId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_FactFindVersionGoals_FactFindGoals_TenantId_GoalId");
    }
}
