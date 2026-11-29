using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Ledger replay §6.1: one record per ledger replay of one holding (scripts 0064, 0065). No RowVersion: a record
/// never changes.</summary>
public class LedgerReplayConfiguration : IEntityTypeConfiguration<LedgerReplay>
{
    public void Configure(EntityTypeBuilder<LedgerReplay> builder)
    {
        builder.ToTable("LedgerReplays");
        builder.Property(replay => replay.PublicId).IsRequired();
        builder.Property(replay => replay.Quantity).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(replay => replay.CostCurrency).HasColumnType("char(3)").IsFixedLength().HasMaxLength(3).IsRequired();
        builder.Property(replay => replay.CostBefore).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(replay => replay.CostAfter).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(replay => replay.ProjectionQuantityBefore).HasColumnType("decimal(18,8)");
        builder.Property(replay => replay.ProjectionCostBefore).HasColumnType("decimal(18,4)");
        builder.Property(replay => replay.CreatedBy).HasMaxLength(450).IsRequired();
        builder.HasIndex(replay => replay.PublicId).IsUnique();
        builder.HasIndex(replay => new { replay.TenantId, replay.ReplayedAt });
        builder.HasIndex(replay => new { replay.AccountId, replay.InstrumentId, replay.ReplayedAt });
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(replay => replay.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(replay => replay.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Instrument>()
            .WithMany()
            .HasForeignKey(replay => replay.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(replay => replay.RanByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        // Backdated-entries §6.1 (script 0065): the entry or the Reversal that caused the record.
        builder.HasIndex(replay => replay.CauseTransactionId).HasFilter("[CauseTransactionId] IS NOT NULL");
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(replay => replay.CauseTransactionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_LedgerReplays_Transactions_TenantId_CauseTransactionId");
        builder.HasMany(replay => replay.Legs)
            .WithOne()
            .HasForeignKey(leg => leg.LedgerReplayId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_LedgerReplayLegs_LedgerReplays_TenantId_LedgerReplayId");
        builder.Navigation(replay => replay.Legs)
            .HasField("_legs")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Ledger replay §6.1: one row per restated leg (script 0064).</summary>
public class LedgerReplayLegConfiguration : IEntityTypeConfiguration<LedgerReplayLeg>
{
    public void Configure(EntityTypeBuilder<LedgerReplayLeg> builder)
    {
        builder.ToTable("LedgerReplayLegs");
        builder.HasKey(leg => leg.Id);
        builder.Property(leg => leg.Id).ValueGeneratedOnAdd();
        builder.Property(leg => leg.CostBefore).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(leg => leg.CostAfter).HasColumnType("decimal(18,4)").IsRequired();
        builder.HasIndex(leg => new { leg.LedgerReplayId, leg.TransactionId }).IsUnique();
        builder.HasIndex(leg => leg.TransactionId);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(leg => leg.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>()
            .WithMany()
            .HasForeignKey(leg => leg.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
