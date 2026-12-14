using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>An adapter of the port <see cref="IScreeningChecks"/>, chosen by the adapter its connection names (ADR 0021
/// rule 3).</summary>
public interface IScreeningChecksAdapter
{
    string Adapter { get; }

    Task<ScreeningCheckResult> ScreenAsync(
        ScreeningConnectionSettings connection,
        ScreeningCheck check,
        CancellationToken cancellationToken);
}

/// <summary>
/// The screening adapter for <c>Adapter = Simulator</c> (docs/features/due-diligence-screening.md R18 to R20, R49):
/// one check at the simulator's screening provider, with the connection's key and timeout. It keeps its own wire types
/// (ADR 0021, no shared contracts) and logs nothing: every failure comes back as a result (R57).
/// </summary>
public sealed class SimulatorScreeningChecks(IHttpClientFactory httpClients) : IScreeningChecksAdapter
{
    public const string HttpClientName = "screening-checks-simulator";
    public const string ApiKeyHeader = "X-Api-Key";

    private readonly IHttpClientFactory _httpClients = httpClients;

    public string Adapter => ScreeningConnectionsConfiguration.SimulatorAdapter;

    public Task<ScreeningCheckResult> ScreenAsync(
        ScreeningConnectionSettings connection,
        ScreeningCheck check,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>ADR 0021 rule 3: sends a check to the adapter its connection names; a connection or an adapter this host
/// does not have is <c>Unreachable</c>.</summary>
public sealed class ScreeningChecksDispatcher(
    ConfiguredScreeningConnections connections,
    IEnumerable<IScreeningChecksAdapter> adapters) : IScreeningChecks
{
    public Task<ScreeningCheckResult> ScreenAsync(string connection, ScreeningCheck check, CancellationToken cancellationToken)
    {
        var settings = connections.Settings.FirstOrDefault(entry => entry.Name == connection);
        var adapter = settings is null ? null : adapters.FirstOrDefault(entry => entry.Adapter == settings.Adapter);
        return adapter is null || settings!.BaseUrl is null
            ? Task.FromResult(ScreeningCheckResult.Failed(Domain.Enums.ScreeningFailure.Unreachable))
            : adapter.ScreenAsync(settings, check, cancellationToken);
    }
}
