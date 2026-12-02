namespace MyWealthV2.Simulator.Seeding;

/// <summary>What one run of the simulator side of the rich seed did (rich-demo-seed R1, R2, R28).</summary>
public enum SimulatorRichSeedResult
{
    Failed = 0,
    Seeded = 1,
    AlreadySeeded = 2,
    NotDevelopment = 3
}

/// <summary>Rich-demo-seed R27–R29: the outside parties' side of the rich seed, <c>simulator --seed-rich</c>.</summary>
public static class SimulatorRichSeed
{
    public const string Argument = "--seed-rich";

    /// <summary>R28: the control log action that marks a world as seeded.</summary>
    public const string LogAction = "RichSeed";

    public static bool IsRequested(string[] args) => false;

    public static Task<SimulatorRichSeedResult> RunAsync(IServiceProvider services, bool isDevelopment, CancellationToken cancellationToken) =>
        Task.FromResult(default(SimulatorRichSeedResult));
}
