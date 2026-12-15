using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.IdentityChecks;

public sealed record StandingIdentityRecord(
    string Source,
    string? FirstName,
    string FamilyName,
    DateOnly DateOfBirth,
    string? DocumentType,
    string? IssuingCountry,
    string? DocumentNumber,
    string? Detail);

/// <summary>
/// Due-diligence-identity-checks R37: records the provider adds when the world is created and again after every reset,
/// from <c>Simulator:IdentityChecks:StandingRecords</c>. A bad entry stops the host before it listens. Every one is an
/// invented person in a source whose name says it is a sample (R44).
/// </summary>
public sealed class IdentityCheckStandingRecords(IReadOnlyList<StandingIdentityRecord> records)
{
    public const string SectionName = "Simulator:IdentityChecks:StandingRecords";

    public IReadOnlyList<StandingIdentityRecord> Records { get; } = records;

    public static IdentityCheckStandingRecords Read(IConfiguration configuration)
    {
        var records = new List<StandingIdentityRecord>();
        foreach (var entry in configuration.GetSection(SectionName).GetChildren())
        {
            var day = IdentityCheckRules.Clean(entry["DateOfBirth"]);
            if (!IdentityCheckRules.IsText(entry["Source"], IdentityCheckRules.SourceMaxLength, required: true)
                || !IdentityCheckRules.IsText(entry["FamilyName"], IdentityCheckRules.NameMaxLength, required: true)
                || !IdentityCheckRules.IsText(entry["FirstName"], IdentityCheckRules.NameMaxLength, required: false)
                || day is null
                || !IdentityCheckRules.TryParseDay(day, out var dateOfBirth)
                || !IdentityCheckRules.IsDocument(entry["DocumentType"], entry["IssuingCountry"], entry["DocumentNumber"])
                || !IdentityCheckRules.IsText(entry["Detail"], IdentityCheckRules.DetailMaxLength, required: false))
            {
                throw new InvalidOperationException(
                    $"{SectionName}:{entry.Key} must have a Source, a FamilyName and a DateOfBirth as yyyy-MM-dd, and may have a " +
                    "FirstName, a Detail, and a DocumentType, an IssuingCountry of two upper-case letters and a DocumentNumber together.");
            }

            records.Add(new StandingIdentityRecord(
                IdentityCheckRules.Clean(entry["Source"])!,
                IdentityCheckRules.Clean(entry["FirstName"]),
                IdentityCheckRules.Clean(entry["FamilyName"])!,
                dateOfBirth!.Value,
                IdentityCheckRules.Clean(entry["DocumentType"]),
                IdentityCheckRules.Clean(entry["IssuingCountry"]),
                IdentityCheckRules.Clean(entry["DocumentNumber"]),
                IdentityCheckRules.Clean(entry["Detail"])));
        }

        return new IdentityCheckStandingRecords(records);
    }

    /// <summary>Adds the standing records when the provider holds no record. Saves.</summary>
    public async Task AddWhenEmptyAsync(SimulatorDbContext db, Guid worldId, DateTimeOffset simulatorNow, CancellationToken cancellationToken)
    {
        if (await db.IdentityRecords.AnyAsync(cancellationToken))
        {
            return;
        }

        var number = 0;
        foreach (var record in Records)
        {
            db.IdentityRecords.Add(IdentityRecord.Add(
                IdentityRecord.IdOf(worldId, ++number), record.Source, record.FirstName, record.FamilyName, record.DateOfBirth,
                record.DocumentType, record.IssuingCountry, record.DocumentNumber, record.Detail, simulatorNow));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R37 at start-up: the world exists by now.</summary>
    public static async Task EnsureAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IdentityCheckStandingRecords>()
            .AddWhenEmptyAsync(db, world.WorldId, world.Now(time.GetUtcNow()), cancellationToken);
    }
}
