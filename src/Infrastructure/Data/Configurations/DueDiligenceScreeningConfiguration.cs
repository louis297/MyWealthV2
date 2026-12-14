using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-screening §6.1: the last send of a screening connection, one row per connection (script
/// 0086).</summary>
public class ScreeningConnectionStateConfiguration : IEntityTypeConfiguration<ScreeningConnectionState>
{
    public void Configure(EntityTypeBuilder<ScreeningConnectionState> builder)
    {
        builder.ToTable("ScreeningConnectionStates");
        builder.HasKey(state => state.Connection);
        builder.Property(state => state.Connection).HasMaxLength(ScreeningConnectionState.ConnectionMaxLength);
    }
}

/// <summary>Due-diligence-screening §6.1: a screening of a party (script 0086).</summary>
public class DueDiligenceScreeningConfiguration : IEntityTypeConfiguration<DueDiligenceScreening>
{
    public void Configure(EntityTypeBuilder<DueDiligenceScreening> builder)
    {
        builder.ToTable("DueDiligenceScreenings");
        builder.Ignore(screening => screening.Particulars);
        builder.Property(screening => screening.PublicId).IsRequired();
        builder.HasIndex(screening => screening.PublicId).IsUnique();
        builder.Property(screening => screening.FirstName).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(screening => screening.MiddleNames).HasMaxLength(PersonParticulars.NameMaxLength);
        builder.Property(screening => screening.FamilyName).HasMaxLength(PersonParticulars.NameMaxLength).IsRequired();
        builder.Property(screening => screening.Connection).HasMaxLength(DueDiligenceScreening.ConnectionMaxLength);
        builder.Property(screening => screening.RequestedByName).HasMaxLength(DueDiligenceScreening.NameMaxLength);
        builder.Property(screening => screening.Reference).HasMaxLength(DueDiligenceScreening.ReferenceMaxLength);
        builder.Property(screening => screening.Searched).HasMaxLength(DueDiligenceScreening.SearchedMaxLength);
        builder.Property(screening => screening.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(screening => screening.RowVersion).IsRowVersion();
        builder.HasIndex(screening => new { screening.Connection, screening.Status, screening.RequestedAt });
        builder.HasIndex(screening => new { screening.PartyId, screening.RequestedAt });
        builder.HasOne<DueDiligenceRecord>()
            .WithMany()
            .HasForeignKey(screening => screening.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreenings_DueDiligenceRecords_TenantId_RecordId");
        builder.HasOne<DueDiligenceParty>()
            .WithMany()
            .HasForeignKey(screening => screening.PartyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreenings_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceSubmission>()
            .WithMany()
            .HasForeignKey(screening => screening.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreenings_DueDiligenceSubmissions_TenantId_SubmissionId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(screening => screening.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreenings_Users_TenantId_RequestedByUserId");
    }
}

/// <summary>Due-diligence-screening §6.1: a hit of a party, with its results and its actions (script 0086).</summary>
public class ScreeningHitConfiguration : IEntityTypeConfiguration<ScreeningHit>
{
    public void Configure(EntityTypeBuilder<ScreeningHit> builder)
    {
        builder.ToTable("DueDiligenceScreeningHits");
        builder.Ignore(hit => hit.Source);
        builder.Ignore(hit => hit.Latest);
        builder.Ignore(hit => hit.Content);
        builder.Ignore(hit => hit.IsDecided);
        builder.Property(hit => hit.PublicId).IsRequired();
        builder.HasIndex(hit => hit.PublicId).IsUnique();
        builder.Property(hit => hit.Connection).HasMaxLength(DueDiligenceScreening.ConnectionMaxLength);
        builder.Property(hit => hit.OutsideId).HasMaxLength(ScreeningHit.OutsideIdMaxLength);
        builder.Property(hit => hit.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(hit => hit.RowVersion).IsRowVersion();
        builder.HasIndex(hit => new { hit.PartyId, hit.Connection, hit.OutsideId })
            .IsUnique()
            .HasFilter("[OutsideId] IS NOT NULL")
            .HasDatabaseName("UX_DueDiligenceScreeningHits_PartyId_Connection_OutsideId");
        builder.HasIndex(hit => new { hit.TenantId, hit.Status, hit.FirstSeenAt });
        builder.HasOne<DueDiligenceRecord>()
            .WithMany()
            .HasForeignKey(hit => hit.RecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHits_DueDiligenceRecords_TenantId_RecordId");
        builder.HasOne<DueDiligenceParty>()
            .WithMany()
            .HasForeignKey(hit => hit.PartyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHits_DueDiligenceParties_TenantId_PartyId");
        builder.HasOne<DueDiligenceScreening>()
            .WithMany()
            .HasForeignKey(hit => hit.LatestScreeningId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHits_DueDiligenceScreenings_TenantId_LatestScreeningId");
        builder.HasOne<CustomerRestriction>()
            .WithMany()
            .HasForeignKey(hit => hit.RestrictionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHits_CustomerRestrictions_TenantId_RestrictionId");
        builder.HasMany(hit => hit.Results)
            .WithOne()
            .HasForeignKey(result => result.HitId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningResults_DueDiligenceScreeningHits_TenantId_HitId");
        builder.Navigation(hit => hit.Results).HasField("_results").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(hit => hit.Actions)
            .WithOne()
            .HasForeignKey(action => action.HitId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHitActions_DueDiligenceScreeningHits_TenantId_HitId");
        builder.Navigation(hit => hit.Actions).HasField("_actions").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Due-diligence-screening §6.1: what a screening carried for a hit (script 0086).</summary>
public class ScreeningResultConfiguration : IEntityTypeConfiguration<ScreeningResult>
{
    public void Configure(EntityTypeBuilder<ScreeningResult> builder)
    {
        builder.ToTable("DueDiligenceScreeningResults");
        builder.HasKey(result => new { result.ScreeningId, result.HitId });
        builder.Ignore(result => result.Entry);
        builder.Property(result => result.OutsideId).HasMaxLength(ScreeningHit.OutsideIdMaxLength);
        builder.Property(result => result.Name).HasMaxLength(ScreeningEntry.NameMaxLength).IsRequired();
        builder.Property(result => result.Country).HasColumnType("char(2)").IsFixedLength();
        builder.Property(result => result.ListName).HasMaxLength(ScreeningEntry.ListNameMaxLength).IsRequired();
        builder.Property(result => result.Detail).HasMaxLength(ScreeningEntry.DetailMaxLength);
        builder.HasIndex(result => result.HitId);
        builder.HasOne<DueDiligenceScreening>()
            .WithMany()
            .HasForeignKey(result => result.ScreeningId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningResults_DueDiligenceScreenings_TenantId_ScreeningId");
    }
}

/// <summary>Due-diligence-screening §6.1: an action on a hit (script 0086).</summary>
public class ScreeningHitActionConfiguration : IEntityTypeConfiguration<ScreeningHitAction>
{
    public void Configure(EntityTypeBuilder<ScreeningHitAction> builder)
    {
        builder.ToTable("DueDiligenceScreeningHitActions");
        builder.Property(action => action.ByName).HasMaxLength(DueDiligenceScreening.NameMaxLength);
        builder.Property(action => action.Note).HasMaxLength(ScreeningHitAction.NoteMaxLength);
        builder.HasIndex(action => new { action.HitId, action.Id });
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(action => action.ByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DueDiligenceScreeningHitActions_Users_TenantId_ByUserId");
    }
}
