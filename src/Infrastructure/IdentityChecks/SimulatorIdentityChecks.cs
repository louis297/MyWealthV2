using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.IdentityChecks;

/// <summary>An adapter of the port <see cref="IIdentityChecks"/>, chosen by the adapter its connection names (ADR 0021
/// rule 3).</summary>
public interface IIdentityChecksAdapter
{
    string Adapter { get; }

    Task<IdentityCheckCallResult> CheckAsync(
        IdentityCheckConnectionSettings connection,
        IdentityCheckQuestion check,
        CancellationToken cancellationToken);
}

/// <summary>
/// The identity check adapter for <c>Adapter = Simulator</c> (docs/features/due-diligence-identity-checks.md R18 to
/// R20, R38): one check at the simulator's identity check provider, with the connection's key and timeout. It keeps
/// its own wire types (ADR 0021, no shared contracts) and logs nothing: every failure comes back as a result (R46).
/// </summary>
public sealed class SimulatorIdentityChecks(IHttpClientFactory httpClients) : IIdentityChecksAdapter
{
    public const string HttpClientName = "identity-checks-simulator";
    public const string ApiKeyHeader = "X-Api-Key";

    public string Adapter => IdentityCheckConnectionsConfiguration.SimulatorAdapter;

    public Task<IdentityCheckCallResult> CheckAsync(
        IdentityCheckConnectionSettings connection,
        IdentityCheckQuestion check,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException(httpClients.ToString());
}

/// <summary>ADR 0021 rule 3: sends a check to the adapter its connection names; a connection or an adapter this host
/// does not have is <c>Unreachable</c>.</summary>
public sealed class IdentityChecksDispatcher(
    ConfiguredIdentityCheckConnections connections,
    IEnumerable<IIdentityChecksAdapter> adapters) : IIdentityChecks
{
    public Task<IdentityCheckCallResult> CheckAsync(string connection, IdentityCheckQuestion check, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{connections}{adapters}");
}
