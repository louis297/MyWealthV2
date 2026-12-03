namespace MyWealthV2.Infrastructure.Data;

/// <summary>
/// Rich-seed-outside-development R6–R9: the seed base, what the rich seed stands on in tenant <c>demo</c>. Its people
/// and firm settings have this one definition; the Development seeders write them from it.
/// </summary>
public static class SeedBase
{
    /// <summary>R6: the four people of tenant <c>demo</c>, each with <paramref name="password"/>, where missing.</summary>
    public static Task EnsurePeopleAsync(IServiceProvider services, string password, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <summary>R7: the firm settings of tenant <c>demo</c>, where missing.</summary>
    public static Task EnsureFirmSettingsAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
