using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Account-monitoring §6: an alert of a Customer (script 0090).</summary>
public class MonitoringAlertConfiguration : IEntityTypeConfiguration<MonitoringAlert>
{
    public void Configure(EntityTypeBuilder<MonitoringAlert> builder)
    {
        builder.ToTable("MonitoringAlerts");
        builder.Property(alert => alert.PublicId).IsRequired();
        builder.HasIndex(alert => alert.PublicId).IsUnique();
        builder.Property(alert => alert.FactKey).HasMaxLength(MonitoringAlert.FactKeyMaxLength);
        builder.Property(alert => alert.RaisedByName).HasMaxLength(MonitoringAlert.NameMaxLength);
        builder.Property(alert => alert.Note).HasMaxLength(MonitoringAlert.NoteMaxLength);
        builder.Property(alert => alert.ClosedByName).HasMaxLength(MonitoringAlert.NameMaxLength);
        builder.Property(alert => alert.ClosingNote).HasMaxLength(MonitoringAlert.NoteMaxLength);
        builder.Property(alert => alert.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(alert => alert.RowVersion).IsRowVersion();
        builder.Ignore(alert => alert.SubjectId);
        builder.HasIndex(alert => new { alert.CustomerId, alert.Rule, alert.FactKey })
            .IsUnique()
            .HasFilter("[FactKey] IS NOT NULL")
            .HasDatabaseName("UX_MonitoringAlerts_CustomerId_Rule_FactKey");
        builder.HasIndex(alert => new { alert.TenantId, alert.Status, alert.RaisedAt });
        builder.HasIndex(alert => new { alert.CustomerId, alert.Status });
        builder.HasOne<User>().WithMany().HasForeignKey(alert => alert.CustomerId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Users_TenantId_CustomerId");
        builder.HasOne<User>().WithMany().HasForeignKey(alert => alert.RaisedByUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Users_TenantId_RaisedByUserId");
        builder.HasOne<User>().WithMany().HasForeignKey(alert => alert.ClosedByUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Users_TenantId_ClosedByUserId");
        builder.HasOne<Account>().WithMany().HasForeignKey(alert => alert.AccountId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Accounts_TenantId_AccountId");
        builder.HasOne<Transaction>().WithMany().HasForeignKey(alert => alert.SubjectTransactionId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Transactions_TenantId_SubjectTransactionId");
        builder.HasOne<Withdrawal>().WithMany().HasForeignKey(alert => alert.SubjectWithdrawalId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_Withdrawals_TenantId_SubjectWithdrawalId");
        builder.HasOne<InKindTransfer>().WithMany().HasForeignKey(alert => alert.SubjectInKindTransferId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringAlerts_InKindTransfers_TenantId_SubjectInKindTransferId");
    }
}

/// <summary>Account-monitoring §6: the time through which the facts of a Tenant were checked (script 0090).</summary>
public class MonitoringCheckStateConfiguration : IEntityTypeConfiguration<MonitoringCheckState>
{
    public void Configure(EntityTypeBuilder<MonitoringCheckState> builder)
    {
        builder.ToTable("MonitoringCheckStates");
        builder.HasKey(state => state.TenantId);
        builder.Property(state => state.TenantId).ValueGeneratedNever();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(state => state.TenantId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MonitoringCheckStates_Tenants_TenantId");
    }
}

/// <summary>Account-monitoring §6: a suspicion record of a Customer and the alerts it names (script 0090).</summary>
public class SuspicionRecordConfiguration : IEntityTypeConfiguration<SuspicionRecord>
{
    public void Configure(EntityTypeBuilder<SuspicionRecord> builder)
    {
        builder.ToTable("SuspicionRecords");
        builder.Property(record => record.PublicId).IsRequired();
        builder.HasIndex(record => record.PublicId).IsUnique();
        builder.Property(record => record.FormedOn).HasColumnType("date");
        builder.Property(record => record.Grounds).HasMaxLength(SuspicionRecord.GroundsMaxLength).IsRequired();
        builder.Property(record => record.OpenedByName).HasMaxLength(SuspicionRecord.NameMaxLength).IsRequired();
        builder.Property(record => record.DecidedByName).HasMaxLength(SuspicionRecord.NameMaxLength);
        builder.Property(record => record.ReportedOn).HasColumnType("date");
        builder.Property(record => record.Reference).HasMaxLength(SuspicionRecord.ReferenceMaxLength);
        builder.Property(record => record.DecisionNote).HasMaxLength(SuspicionRecord.NoteMaxLength);
        builder.Property(record => record.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(record => record.RowVersion).IsRowVersion();
        builder.HasIndex(record => new { record.TenantId, record.OpenedAt });
        builder.HasIndex(record => record.CustomerId);
        builder.HasOne<User>().WithMany().HasForeignKey(record => record.CustomerId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SuspicionRecords_Users_TenantId_CustomerId");
        builder.HasOne<User>().WithMany().HasForeignKey(record => record.OpenedByUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SuspicionRecords_Users_TenantId_OpenedByUserId");
        builder.HasOne<User>().WithMany().HasForeignKey(record => record.DecidedByUserId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SuspicionRecords_Users_TenantId_DecidedByUserId");
        builder.HasMany(record => record.Alerts).WithOne().HasForeignKey(row => row.SuspicionRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SuspicionRecordAlerts_SuspicionRecords_TenantId_SuspicionRecordId");
        builder.Navigation(record => record.Alerts).HasField("_alerts").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class SuspicionRecordAlertConfiguration : IEntityTypeConfiguration<SuspicionRecordAlert>
{
    public void Configure(EntityTypeBuilder<SuspicionRecordAlert> builder)
    {
        builder.ToTable("SuspicionRecordAlerts");
        builder.HasKey(row => new { row.SuspicionRecordId, row.AlertId });
        builder.HasIndex(row => row.AlertId);
        builder.HasOne<MonitoringAlert>().WithMany().HasForeignKey(row => row.AlertId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SuspicionRecordAlerts_MonitoringAlerts_TenantId_AlertId");
    }
}
