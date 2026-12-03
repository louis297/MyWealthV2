namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// What the checks before the first write found (rich-seed-outside-development R3): every failed check, and the password
/// of R2 when it passed.
/// </summary>
public sealed record RichSeedCheckResult(IReadOnlyList<string> Problems, string? Password)
{
    public bool Passed => Problems.Count == 0 && Password is not null;
}

/// <summary>Rich-seed-outside-development R3: what the platform side checks before its first write.</summary>
public static class RichSeedChecks
{
    public static Task<RichSeedCheckResult> RunAsync(
        IServiceProvider services, bool isDevelopment, RichSeedSettings settings, DateOnly runDay, CancellationToken cancellationToken) =>
        Task.FromResult(new RichSeedCheckResult(["not checked"], null));
}
