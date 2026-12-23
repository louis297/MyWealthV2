using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Goal-projections §6: the projections of an advice record (script 0101). The database keeps RESTRICT; the client
/// deletes the rows that a save writes again and those of a record that is discarded. The unique indexes are named here so that
/// a save deletes a row before it inserts the one that takes its place.</summary>
public class AdviceProjectionConfiguration : IEntityTypeConfiguration<AdviceProjection>
{
    public void Configure(EntityTypeBuilder<AdviceProjection> builder)
    {
        builder.ToTable("AdviceProjections");
        builder.Property(row => row.Currency).HasColumnName("CurrencyCode").HasColumnType("char(3)").IsFixedLength().IsRequired();
        builder.Property(row => row.OtherAmount).HasPrecision(19, 4);
        builder.Property(row => row.ContributionPerYear).HasPrecision(19, 4);
        builder.Property(row => row.ReturnProfile).HasMaxLength(RiskQuestionnaireContent.ProfileNameMaxLength).IsRequired();
        builder.Property(row => row.ReturnPercent).HasPrecision(5, 2);
        builder.Property(row => row.InflationPercent).HasPrecision(5, 2);
        builder.Property(row => row.ContributionGrowthPercent).HasPrecision(5, 2);
        builder.Property(row => row.SpendingReturnPercent).HasPrecision(5, 2);
        builder.Property(row => row.StartingAmount).HasPrecision(19, 4);
        builder.Property(row => row.Projected).HasPrecision(28, 4);
        builder.Property(row => row.Comparison).HasConversion<byte?>();
        builder.Property(row => row.Difference).HasPrecision(28, 4);
        builder.Property(row => row.Weekly).HasPrecision(28, 4);
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(row => new { row.AdviceRecordId, row.Position }).IsUnique();
        builder.HasIndex(row => new { row.AdviceRecordId, row.GoalId }).IsUnique();
        builder.HasOne<AdviceRecord>()
            .WithMany(record => record.Projections)
            .HasForeignKey(row => row.AdviceRecordId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_AdviceProjections_AdviceRecords_TenantId_AdviceRecordId");
        builder.HasOne<FactFindGoal>()
            .WithMany()
            .HasForeignKey(row => row.GoalId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceProjections_FactFindGoals_TenantId_GoalId");
        builder.HasOne(row => row.AssumptionsVersion)
            .WithMany()
            .HasForeignKey(row => row.AssumptionsVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceProjections_ProjectionAssumptionVersions_TenantId_AssumptionsVersionId");
        builder.HasMany(row => row.Accounts)
            .WithOne()
            .HasForeignKey(account => account.ProjectionId)
            .OnDelete(DeleteBehavior.ClientCascade)
            .HasConstraintName("FK_AdviceProjectionAccounts_AdviceProjections_TenantId_ProjectionId");
        builder.Navigation(row => row.Accounts)
            .HasField("_accounts")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Goal-projections §6: the accounts that a projection counts.</summary>
public class AdviceProjectionAccountConfiguration : IEntityTypeConfiguration<AdviceProjectionAccount>
{
    public void Configure(EntityTypeBuilder<AdviceProjectionAccount> builder)
    {
        builder.ToTable("AdviceProjectionAccounts");
        builder.HasKey(row => new { row.ProjectionId, row.AccountId });
        builder.Property(row => row.Value).HasPrecision(19, 4);
        builder.HasIndex(row => new { row.AdviceRecordId, row.AccountId }).IsUnique();
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(row => row.AccountId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdviceProjectionAccounts_Accounts_TenantId_AccountId");

        // No key of the database: the row gets the id of a record that is stored with it.
        builder.HasOne(row => row.AdviceRecord)
            .WithMany()
            .HasForeignKey(row => row.AdviceRecordId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
