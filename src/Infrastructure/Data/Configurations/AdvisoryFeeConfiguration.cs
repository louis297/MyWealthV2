using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Advisory fee accrual §6.1: a tenant's advisory fee schedules and their bands (script 0070).</summary>
public class AdvisoryFeeScheduleConfiguration : IEntityTypeConfiguration<AdvisoryFeeSchedule>
{
    public void Configure(EntityTypeBuilder<AdvisoryFeeSchedule> builder)
    {
        builder.ToTable("AdvisoryFeeSchedules");
        builder.Property(schedule => schedule.PublicId).IsRequired();
        builder.Property(schedule => schedule.Currency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(schedule => schedule.EffectiveFrom).HasColumnType("date").IsRequired();
        builder.Property(schedule => schedule.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(schedule => schedule.RowVersion).IsRowVersion();
        builder.Ignore(schedule => schedule.Bands);
        builder.HasIndex(schedule => schedule.PublicId).IsUnique();
        builder.HasIndex(schedule => new { schedule.TenantId, schedule.Currency, schedule.EffectiveFrom }).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(schedule => schedule.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(schedule => schedule.Currency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(schedule => schedule.BandRows)
            .WithOne()
            .HasForeignKey(band => band.AdvisoryFeeScheduleId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AdvisoryFeeBands_AdvisoryFeeSchedules_TenantId_AdvisoryFeeScheduleId");
        builder.Navigation(schedule => schedule.BandRows)
            .HasField("_bands")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class AdvisoryFeeBandConfiguration : IEntityTypeConfiguration<AdvisoryFeeBand>
{
    public void Configure(EntityTypeBuilder<AdvisoryFeeBand> builder)
    {
        builder.ToTable("AdvisoryFeeBands");
        builder.Property(band => band.FromAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(band => band.RatePercent).HasColumnType("decimal(7,4)").IsRequired();
    }
}

/// <summary>Advisory fee accrual §6.1: one stored execution per Tenant and through date (script 0070).</summary>
public class AdvisoryFeeRunConfiguration : IEntityTypeConfiguration<AdvisoryFeeRun>
{
    public void Configure(EntityTypeBuilder<AdvisoryFeeRun> builder)
    {
        builder.ToTable("AdvisoryFeeRuns");
        builder.Property(run => run.PublicId).IsRequired();
        builder.Property(run => run.ThroughDate).HasColumnType("date").IsRequired();
        builder.Property(run => run.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(run => run.PublicId).IsUnique();
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(run => run.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(run => run.RanByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        // Advisory-fee-at-closure R6: the Account of a closure run (script 0072).
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(run => run.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Advisory fee accrual §6.1: one accrual row per Custodial account and UTC day (script 0070).</summary>
public class AdvisoryFeeAccrualConfiguration : IEntityTypeConfiguration<AdvisoryFeeAccrual>
{
    public void Configure(EntityTypeBuilder<AdvisoryFeeAccrual> builder)
    {
        builder.ToTable("AdvisoryFeeAccruals");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).ValueGeneratedOnAdd();
        builder.Property(row => row.Date).HasColumnName("AccrualDate").HasColumnType("date").IsRequired();
        builder.Property(row => row.Value).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(row => row.EffectiveRatePercent).HasColumnType("decimal(7,4)").IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,8)").IsRequired();
        builder.HasIndex(row => new { row.AccountId, row.Date }).IsUnique();
        builder.HasIndex(row => row.AdvisoryFeeRunId);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(row => row.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoredValuation>()
            .WithMany()
            .HasForeignKey(row => row.StoredValuationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AdvisoryFeeSchedule>()
            .WithMany()
            .HasForeignKey(row => row.AdvisoryFeeScheduleId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AdvisoryFeeRun>()
            .WithMany()
            .HasForeignKey(row => row.AdvisoryFeeRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AdvisoryFeeCharge>()
            .WithMany()
            .HasForeignKey(row => row.AdvisoryFeeChargeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(row => row.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Advisory fee collection §6.1: what one Custodial account owes for its complete billing periods (script 0071).</summary>
public class AdvisoryFeeChargeConfiguration : IEntityTypeConfiguration<AdvisoryFeeCharge>
{
    public void Configure(EntityTypeBuilder<AdvisoryFeeCharge> builder)
    {
        builder.ToTable("AdvisoryFeeCharges");
        builder.Property(charge => charge.PublicId).IsRequired();
        builder.Property(charge => charge.Currency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(charge => charge.PeriodFrom).HasColumnType("date").IsRequired();
        builder.Property(charge => charge.PeriodTo).HasColumnType("date").IsRequired();
        builder.Property(charge => charge.AverageValue).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(charge => charge.AccruedAmount).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(charge => charge.Amount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(charge => charge.CollectedAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(charge => charge.WaivedAmount).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(charge => charge.WaiveNote).HasMaxLength(500);
        builder.Property(charge => charge.CreatedBy).HasMaxLength(450).IsRequired();
        builder.Property(charge => charge.RowVersion).IsRowVersion();
        builder.Ignore(charge => charge.Unpaid);
        builder.HasIndex(charge => charge.PublicId).IsUnique();
        builder.HasIndex(charge => new { charge.TenantId, charge.AccountId, charge.PeriodTo });
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(charge => charge.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(charge => charge.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AdvisoryFeeRun>()
            .WithMany()
            .HasForeignKey(charge => charge.AdvisoryFeeRunId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>()
            .WithMany()
            .HasForeignKey(charge => charge.Currency)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(charge => charge.WaivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
