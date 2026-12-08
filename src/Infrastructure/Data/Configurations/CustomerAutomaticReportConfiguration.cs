using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Report-batches §6: <c>CustomerAutomaticReports</c>. The tenant composite key exists in the schema script only.</summary>
public class CustomerAutomaticReportConfiguration : IEntityTypeConfiguration<CustomerAutomaticReport>
{
    public void Configure(EntityTypeBuilder<CustomerAutomaticReport> builder)
    {
        builder.ToTable("CustomerAutomaticReports");
        builder.Property(choice => choice.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(choice => choice.RowVersion).IsRowVersion();
        builder.HasIndex(choice => new { choice.TenantId, choice.CustomerId, choice.ReportId }).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(choice => choice.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(choice => choice.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Report>().WithMany().HasForeignKey(choice => choice.ReportId).OnDelete(DeleteBehavior.Restrict);
    }
}
