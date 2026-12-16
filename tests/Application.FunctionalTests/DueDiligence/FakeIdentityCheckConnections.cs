using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The functional host's identity check connections (due-diligence-identity-checks §9.1): one connection,
/// <c>simulator</c>, whose provider holds what it is sent in New Zealand. Reset before each test.</summary>
internal sealed class FakeIdentityCheckConnections : IIdentityCheckConnections
{
    public const string Simulator = "simulator";

    private static readonly IReadOnlyList<IdentityCheckConnectionInfo> Configured = [new(Simulator, "Simulator", "NZ")];

    /// <summary>A test that needs a host on which <c>simulator</c> is not configured sets it.</summary>
    public bool Unconfigured { get; set; }

    public IReadOnlyList<IdentityCheckConnectionInfo> All => Unconfigured ? [] : Configured;

    public bool IsConfigured(string? name) => Find(name) is not null;

    public IdentityCheckConnectionInfo? Find(string? name) => All.FirstOrDefault(entry => entry.Name == name);

    public void Reset() => Unconfigured = false;
}
