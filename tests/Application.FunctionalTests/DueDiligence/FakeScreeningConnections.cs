using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The functional host's screening connections (due-diligence-screening §9.1): one connection,
/// <c>simulator</c>, whose provider holds what it is sent in New Zealand. Reset before each test.</summary>
internal sealed class FakeScreeningConnections : IScreeningConnections
{
    public const string Simulator = "simulator";

    private static readonly IReadOnlyList<ScreeningConnectionInfo> Configured = [new(Simulator, "Simulator", "NZ")];

    /// <summary>A test that needs a host on which <c>simulator</c> is not configured sets it.</summary>
    public bool Unconfigured { get; set; }

    public IReadOnlyList<ScreeningConnectionInfo> All => Unconfigured ? [] : Configured;

    public bool IsConfigured(string? name) => Find(name) is not null;

    public ScreeningConnectionInfo? Find(string? name) => All.FirstOrDefault(entry => entry.Name == name);

    public void Reset() => Unconfigured = false;
}
