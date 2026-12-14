using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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
