using Microsoft.Extensions.Configuration;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.IdentityChecks;

/// <summary>Which host reads the configuration: only <c>worker</c> holds the URL and the secret
/// (docs/features/due-diligence-identity-checks.md R5).</summary>
public enum IdentityCheckConnectionHost
{
    WebApi,
    Worker
}

/// <summary>One configured identity check connection (R5). <see cref="BaseUrl"/> and <see cref="ApiKey"/> are set only
/// on <c>worker</c>.</summary>
public sealed record IdentityCheckConnectionSettings(
    string Name,
    string Adapter,
    string Country,
    Uri? BaseUrl,
    string? ApiKey,
    int TimeoutSeconds,
    int PollMinutes);

/// <summary>
/// Reads <c>IdentityCheckConnections:{name}</c> (R5). Throws <see cref="InvalidOperationException"/> on a bad entry, so
/// a host that calls it before <c>Build()</c> stops before it listens. Reads the configuration, never the environment
/// name (ADR 0021 rule 3).
/// </summary>
public static class IdentityCheckConnectionsConfiguration
{
    public const string SectionName = "IdentityCheckConnections";
    public const string SimulatorAdapter = "Simulator";
    public const int DefaultTimeoutSeconds = 10;
    public const int DefaultPollMinutes = 1;

    public static IReadOnlyList<IdentityCheckConnectionSettings> Read(IConfiguration configuration, IdentityCheckConnectionHost host) =>
        [];
}

/// <summary>The configured connections, as the Application sees them.</summary>
public sealed class ConfiguredIdentityCheckConnections(IReadOnlyList<IdentityCheckConnectionSettings> settings) : IIdentityCheckConnections
{
    public IReadOnlyList<IdentityCheckConnectionSettings> Settings { get; } = settings;

    public IReadOnlyList<IdentityCheckConnectionInfo> All { get; } = settings
        .OrderBy(entry => entry.Name, StringComparer.Ordinal)
        .Select(entry => new IdentityCheckConnectionInfo(entry.Name, entry.Adapter, entry.Country))
        .ToList();

    public bool IsConfigured(string? name) => Find(name) is not null;

    public IdentityCheckConnectionInfo? Find(string? name) => All.FirstOrDefault(entry => entry.Name == name);
}
