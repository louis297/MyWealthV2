using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.Screening;

public sealed record StandingScreeningEntry(
    ScreeningEntryKind Kind,
    string? FirstName,
    string FamilyName,
    DateOnly? DateOfBirth,
    string? Country,
    string ListName,
    string? Detail);

/// <summary>
/// Due-diligence-screening R48: entries the provider adds when the world is created and again after every reset, from
/// <c>Simulator:Screening:StandingEntries</c>. A bad entry stops the host before it listens. Every one is an invented
/// person (R55).
/// </summary>
public sealed class ScreeningStandingEntries(IReadOnlyList<StandingScreeningEntry> entries)
{
    public const string SectionName = "Simulator:Screening:StandingEntries";

    public IReadOnlyList<StandingScreeningEntry> Entries { get; } = entries;

    public static ScreeningStandingEntries Read(IConfiguration configuration)
    {
        var entries = new List<StandingScreeningEntry>();
        foreach (var entry in configuration.GetSection(SectionName).GetChildren())
        {
            if (!ScreeningRules.TryParseKind(entry["Kind"], out var kind)
                || !ScreeningRules.IsName(entry["FamilyName"], required: true)
                || !ScreeningRules.IsName(entry["FirstName"], required: false)
                || !ScreeningRules.TryParseDay(ScreeningRules.Clean(entry["DateOfBirth"]), out var dateOfBirth)
                || !ScreeningRules.IsCountry(ScreeningRules.Clean(entry["Country"]))
                || !ScreeningRules.IsText(entry["ListName"], ScreeningRules.ListNameMaxLength, required: true)
                || !ScreeningRules.IsText(entry["Detail"], ScreeningRules.DetailMaxLength, required: false))
            {
                throw new InvalidOperationException(
                    $"{SectionName}:{entry.Key} must have a Kind (PoliticallyExposedPerson or Sanctions), a FamilyName and a " +
                    "ListName, and may have a FirstName, a DateOfBirth as yyyy-MM-dd, a Country of two upper-case letters and a Detail.");
            }

            entries.Add(new StandingScreeningEntry(
                kind,
                ScreeningRules.Clean(entry["FirstName"]),
                ScreeningRules.Clean(entry["FamilyName"])!,
                dateOfBirth,
                ScreeningRules.Clean(entry["Country"]),
                ScreeningRules.Clean(entry["ListName"])!,
                ScreeningRules.Clean(entry["Detail"])));
        }

        return new ScreeningStandingEntries(entries);
    }

    /// <summary>Adds the standing entries when the provider holds no entry. Saves.</summary>
    public async Task AddWhenEmptyAsync(SimulatorDbContext db, Guid worldId, DateTimeOffset simulatorNow, CancellationToken cancellationToken)
    {
        if (await db.ScreeningEntries.AnyAsync(cancellationToken))
        {
            return;
        }

        var number = 0;
        foreach (var entry in Entries)
        {
            db.ScreeningEntries.Add(ScreeningEntry.Add(
                ScreeningEntry.IdOf(worldId, ++number), entry.Kind, entry.FirstName, entry.FamilyName, entry.DateOfBirth,
                entry.Country, entry.ListName, entry.Detail, simulatorNow));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R48 at start-up: the world exists by now.</summary>
    public static async Task EnsureAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<ScreeningStandingEntries>()
            .AddWhenEmptyAsync(db, world.WorldId, world.Now(time.GetUtcNow()), cancellationToken);
    }
}
