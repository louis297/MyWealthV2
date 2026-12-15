using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Infrastructure.Data.Configurations;

/// <summary>Due-diligence-identity-checks §6.1: the last send of an identity check connection, one row per connection
/// (script 0089).</summary>
public class IdentityCheckConnectionStateConfiguration : IEntityTypeConfiguration<IdentityCheckConnectionState>
{
    public void Configure(EntityTypeBuilder<IdentityCheckConnectionState> builder)
    {
        builder.ToTable("IdentityCheckConnectionStates");
        builder.HasKey(state => state.Connection);
        builder.Property(state => state.Connection).HasMaxLength(IdentityCheckConnectionState.ConnectionMaxLength);
    }
}
