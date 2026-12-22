using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Portfolio-purpose §6: script 0096 owns the table and its composite tenant FK.</summary>
public class PortfolioSuitedProfileConfiguration : IEntityTypeConfiguration<PortfolioSuitedProfile>
{
    public void Configure(EntityTypeBuilder<PortfolioSuitedProfile> builder)
    {
        builder.ToTable("PortfolioSuitedProfiles");
        builder.Property(row => row.Name).HasMaxLength(RiskQuestionnaireContent.ProfileNameMaxLength).IsRequired();
        builder.Property(row => row.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(row => new { row.PortfolioId, row.Name }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
