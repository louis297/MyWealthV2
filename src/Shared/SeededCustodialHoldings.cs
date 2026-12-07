namespace MyWealthV2.Shared;

/// <summary>
/// In-kind transfers R61, §9.1: the holdings TestSeed gives the demo Custodial account of each firm. The AppHost gives
/// them to each firm's USD safekeeping account on the simulator custodian, so the first reconciliation agrees.
/// </summary>
public static class SeededCustodialHoldings
{
    /// <summary>The net quantity of each Instrument the seeded Transactions leave in the USD Custodial account.</summary>
    public static IReadOnlyList<(string Symbol, decimal Quantity)> Usd { get; } = [("VTI", 30m), ("AAPL", 20m)];
}
