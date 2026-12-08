using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Report-batches §6: <c>ReportBatchItems</c>. The tenant composite keys exist in the schema script only.</summary>
public class ReportBatchItemConfiguration : IEntityTypeConfiguration<ReportBatchItem>
{
    public void Configure(EntityTypeBuilder<ReportBatchItem> builder)
    {
        builder.ToTable("ReportBatchItems");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedOnAdd();
        builder.HasIndex(item => new { item.BatchId, item.CustomerId }).IsUnique();
        builder.HasIndex(item => item.ExecutionId).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(item => item.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReportBatch>().WithMany().HasForeignKey(item => item.BatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Execution).WithMany().HasForeignKey(item => item.ExecutionId).OnDelete(DeleteBehavior.Restrict);
    }
}
