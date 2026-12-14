using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.Screening;

/// <summary>Due-diligence-screening R49 to R51: the screening provider on the party surface.</summary>
public static class ScreeningPartyEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static RouteGroupBuilder MapScreeningPartyEndpoints(this RouteGroupBuilder party)
    {
        party.MapPost("/screening/checks", CheckAsync);
        return party;
    }

    /// <summary>
    /// R49, R50: one check. A body outside the rules → 400; while the mode is Unavailable → 503 and nothing stored; the
    /// same check id and body again → the stored answer, also when the lists changed since; the same id with another
    /// body → 409. Otherwise the entries that may match, the highest score first.
    /// </summary>
    private static async Task<IResult> CheckAsync(CheckRequest body, SimulatorDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!ScreeningRules.IsText(body.CheckId, ScreeningRules.CheckIdMaxLength, required: true)
            || !ScreeningRules.IsName(body.FamilyName, required: true)
            || !ScreeningRules.IsName(body.FirstName, required: false)
            || !ScreeningRules.IsName(body.MiddleNames, required: false)
            || body.DateOfBirth is null
            || !ScreeningRules.TryParseDay(body.DateOfBirth, out var day))
        {
            return Results.BadRequest();
        }

        var settings = await db.ScreeningSettings.AsNoTracking().SingleAsync(cancellationToken);
        if (settings.Mode == ScreeningMode.Unavailable)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var checkId = body.CheckId!.Trim();
        var firstName = ScreeningRules.Clean(body.FirstName);
        var middleNames = ScreeningRules.Clean(body.MiddleNames);
        var familyName = ScreeningRules.Clean(body.FamilyName)!;
        var dateOfBirth = day!.Value;
        var known = await db.ScreeningChecks.AsNoTracking().SingleOrDefaultAsync(row => row.CheckId == checkId, cancellationToken);
        if (known is not null)
        {
            return Replay(known, firstName, middleNames, familyName, dateOfBirth);
        }

        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        var realNow = time.GetUtcNow();
        try
        {
            ScreeningCheck? check = null;
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await ScreeningBook.LockAsync(db, cancellationToken);
                var number = await db.ScreeningChecks.CountAsync(cancellationToken) + 1;
                var entries = await db.ScreeningEntries.AsNoTracking()
                    .Where(entry => entry.RemovedAt == null)
                    .OrderBy(entry => entry.Id)
                    .ToListAsync(cancellationToken);
                var matches = entries
                    .Where(entry => ScreeningRules.Matches(entry, firstName, familyName))
                    .Select(entry => (Entry: entry, Score: ScreeningRules.Score(entry, dateOfBirth)))
                    .OrderByDescending(match => match.Score)
                    .ThenBy(match => match.Entry.Id)
                    .ToList();
                var reference = ScreeningCheck.ReferenceOf(world.WorldId, number);
                var answer = new CheckAnswer(
                    reference,
                    matches.Take(ScreeningRules.MaxHits).Select(match => new CheckHit(
                        match.Entry.EntryId, match.Entry.Kind.ToString(), match.Entry.Name, match.Entry.DateOfBirth, match.Entry.Country,
                        match.Entry.ListName, match.Entry.Detail, match.Score)).ToList(),
                    matches.Count > ScreeningRules.MaxHits);
                check = ScreeningCheck.Answered(checkId, firstName, middleNames, familyName, dateOfBirth, reference,
                    JsonSerializer.Serialize(answer, Json), realNow, world.Now(realNow));
                db.ScreeningChecks.Add(check);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
            return Results.Content(check!.Answer, "application/json");
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var winner = await db.ScreeningChecks.AsNoTracking().SingleOrDefaultAsync(row => row.CheckId == checkId, cancellationToken);
            return winner is null
                ? Results.StatusCode(StatusCodes.Status409Conflict)
                : Replay(winner, firstName, middleNames, familyName, dateOfBirth);
        }
    }

    private static IResult Replay(ScreeningCheck known, string? firstName, string? middleNames, string familyName, DateOnly dateOfBirth) =>
        known.SameAs(firstName, middleNames, familyName, dateOfBirth)
            ? Results.Content(known.Answer, "application/json")
            : Results.StatusCode(StatusCodes.Status409Conflict);
}

/// <summary>The lock every write on the provider's checks and entries holds until its transaction ends, so numbers follow
/// the order the writes happen in.</summary>
public static class ScreeningBook
{
    public static Task LockAsync(SimulatorDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("SELECT 1 FROM [ScreeningSettings] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = 1", cancellationToken);
}

public sealed record CheckRequest(string? CheckId, string? FirstName, string? MiddleNames, string? FamilyName, string? DateOfBirth);

public sealed record CheckAnswer(string Reference, IReadOnlyList<CheckHit> Hits, bool More);

public sealed record CheckHit(
    string Id,
    string Kind,
    string Name,
    DateOnly? DateOfBirth,
    string? Country,
    string ListName,
    string? Detail,
    int Score);
