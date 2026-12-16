namespace MyWealthV2.Application.DueDiligence;

/// <summary>A configured identity check connection as the platform may show it: its name, adapter and the country
/// where its provider holds what it is sent; never its URL or key (docs/features/due-diligence-identity-checks.md R5,
/// R7).</summary>
public sealed record IdentityCheckConnectionInfo(string Name, string Adapter, string Country);

/// <summary>The identity check connections configured on this host (R5).</summary>
public interface IIdentityCheckConnections
{
    /// <summary>Every configured connection, sorted by name.</summary>
    IReadOnlyList<IdentityCheckConnectionInfo> All { get; }

    /// <summary>True when <paramref name="name"/> is a connection configured on this host.</summary>
    bool IsConfigured(string? name);

    /// <summary>The connection named <paramref name="name"/>, or null when it is not configured on this host.</summary>
    IdentityCheckConnectionInfo? Find(string? name);
}
