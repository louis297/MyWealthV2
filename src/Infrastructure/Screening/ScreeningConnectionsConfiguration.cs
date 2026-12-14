using Microsoft.Extensions.Configuration;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>Which host reads the configuration: only <c>worker</c> holds the URL and the secret
/// (docs/features/due-diligence-screening.md R5).</summary>
public enum ScreeningConnectionHost
{
    WebApi,
    Worker
}

/// <summary>One configured screening connection (R5). <see cref="BaseUrl"/> and <see cref="ApiKey"/> are set only on
/// <c>worker</c>.</summary>
public sealed record ScreeningConnectionSettings(
    string Name,
    string Adapter,
    string Country,
    Uri? BaseUrl,
    string? ApiKey,
    int TimeoutSeconds,
    int PollMinutes);

/// <summary>Reads <c>ScreeningConnections:{name}</c> (R5).</summary>
public static class ScreeningConnectionsConfiguration
{
    public const string SectionName = "ScreeningConnections";

    public static IReadOnlyList<ScreeningConnectionSettings> Read(IConfiguration configuration, ScreeningConnectionHost host) => [];
}

/// <summary>The configured connections, as the Application sees them.</summary>
public sealed class ConfiguredScreeningConnections(IReadOnlyList<ScreeningConnectionSettings> settings) : IScreeningConnections
{
    public IReadOnlyList<ScreeningConnectionSettings> Settings { get; } = settings;

    public IReadOnlyList<ScreeningConnectionInfo> All { get; } = [];

    public bool IsConfigured(string? name) => false;

    public ScreeningConnectionInfo? Find(string? name) => null;
}
