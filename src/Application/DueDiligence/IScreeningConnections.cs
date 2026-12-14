namespace MyWealthV2.Application.DueDiligence;

/// <summary>A configured screening connection as the platform may show it: its name, adapter and the country where
/// its provider holds what it is sent; never its URL or key (docs/features/due-diligence-screening.md R5, R7).</summary>
public sealed record ScreeningConnectionInfo(string Name, string Adapter, string Country);

/// <summary>The screening connections configured on this host (R5).</summary>
public interface IScreeningConnections
{
    /// <summary>Every configured connection, sorted by name.</summary>
    IReadOnlyList<ScreeningConnectionInfo> All { get; }

    /// <summary>True when <paramref name="name"/> is a connection configured on this host.</summary>
    bool IsConfigured(string? name);

    /// <summary>The connection named <paramref name="name"/>, or null when it is not configured on this host.</summary>
    ScreeningConnectionInfo? Find(string? name);
}
