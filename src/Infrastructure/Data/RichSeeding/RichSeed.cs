namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>What one run of the rich seed did (rich-demo-seed R1–R4). The host maps it to its exit code.</summary>
public enum RichSeedResult
{
    Failed = 0,
    Seeded = 1,
    AlreadySeeded = 2,
    NotDevelopment = 3
}

/// <summary>
/// Rich-demo-seed: the platform side of the rich seed, a Development-only developer command,
/// <c>webapi --seed-rich</c>, that fills tenant <c>demo</c> with a year of data for designing the portals.
/// </summary>
public static class RichSeed
{
    public const string Argument = "--seed-rich";

    /// <summary>R4: the marker. Its presence in tenant <c>demo</c> means the rich seed has run on this database.</summary>
    public const string MarkerEmail = "rich-adviser-1@localhost";

    /// <summary>R1: only when the first argument is exactly <see cref="Argument"/>.</summary>
    public static bool IsRequested(string[] args) => false;

    public static Task<RichSeedResult> RunAsync(
        IServiceProvider services, bool isDevelopment, CancellationToken cancellationToken) =>
        Task.FromResult(default(RichSeedResult));
}
