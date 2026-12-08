using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Report-batches §6: <c>ReportBatches</c>. The tenant composite keys exist in the schema script only.</summary>
public class ReportBatchConfiguration : IEntityTypeConfiguration<ReportBatch>
{
    public void Configure(EntityTypeBuilder<ReportBatch> builder)
    {
        builder.ToTable("ReportBatches");
        builder.Property(batch => batch.PublicId).IsRequired();
        builder.Property(batch => batch.TriggerKind).HasMaxLength(20).IsRequired();
        builder.Property(batch => batch.ParametersJson).IsRequired();
        builder.Property(batch => batch.StartError).HasMaxLength(2000);
        builder.Property(batch => batch.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(batch => batch.RowVersion).IsRowVersion();
        builder.HasIndex(batch => batch.PublicId).IsUnique();
        builder.HasIndex(batch => new { batch.TenantId, batch.Created });
        builder.HasOne<Report>().WithMany().HasForeignKey(batch => batch.ReportId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(batch => batch.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReportSchedule>().WithMany().HasForeignKey(batch => batch.ScheduleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(batch => batch.TriggeredByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
