using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.IdentityChecks;

/// <summary>Due-diligence-identity-checks R38 to R41: the identity check provider on the party surface. Its route says
/// <c>identity-checks</c>, never <c>identity</c> alone, which is the platform's sign-in host.</summary>
public static class IdentityCheckPartyEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static RouteGroupBuilder MapIdentityCheckPartyEndpoints(this RouteGroupBuilder party)
    {
        party.MapPost("/identity-checks/checks", CheckAsync);
        return party;
    }

    /// <summary>
    /// R38 to R41: one check. A body outside the rules → 400; while the mode is Unavailable → 503 and nothing stored; the
    /// same check id and body again → the stored answer, also when the records changed since; the same id with another
    /// body → 409. Otherwise one result for each source, sorted by its name, at most 10.
    /// </summary>
    private static async Task<IResult> CheckAsync(
        IdentityCheckRequest body, SimulatorDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!IdentityCheckRules.IsText(body.CheckId, IdentityCheckRules.CheckIdMaxLength, required: true)
            || !IdentityCheckRules.IsText(body.FamilyName, IdentityCheckRules.NameMaxLength, required: true)
            || !IdentityCheckRules.IsText(body.FirstName, IdentityCheckRules.NameMaxLength, required: false)
            || !IdentityCheckRules.IsText(body.MiddleNames, IdentityCheckRules.NameMaxLength, required: false)
            || body.DateOfBirth is null
            || !IdentityCheckRules.TryParseDay(body.DateOfBirth, out var day)
            || (body.Document is { } sent
                && (!IdentityCheckRules.IsDocument(sent.Type, sent.IssuingCountry, sent.Number)
                    || IdentityCheckRules.Clean(sent.Type) is null
                    || !IdentityCheckRules.TryParseDay(sent.ExpiryDate, out _))))
        {
            return Results.BadRequest();
        }

        var settings = await db.IdentityCheckSettings.AsNoTracking().SingleAsync(cancellationToken);
        if (settings.Mode == IdentityCheckMode.Unavailable)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var checkId = body.CheckId!.Trim();
        var firstName = IdentityCheckRules.Clean(body.FirstName);
        var middleNames = IdentityCheckRules.Clean(body.MiddleNames);
        var familyName = IdentityCheckRules.Clean(body.FamilyName)!;
        var dateOfBirth = day!.Value;
        IdentityCheckRules.TryParseDay(body.Document?.ExpiryDate, out var expiry);
        var document = body.Document is { } given
            ? new IdentityCheckDocument(IdentityCheckRules.Clean(given.Type)!, given.IssuingCountry!.Trim(), IdentityCheckRules.Clean(given.Number)!, expiry)
            : null;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new { checkId, firstName, middleNames, familyName, dateOfBirth, document }, Json)));
        var known = await db.IdentityChecks.AsNoTracking().SingleOrDefaultAsync(row => row.CheckId == checkId, cancellationToken);
        if (known is not null)
        {
            return Replay(known, hash);
        }

        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        var realNow = time.GetUtcNow();
        try
        {
            IdentityCheck? check = null;
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await IdentityCheckBook.LockAsync(db, cancellationToken);
                var number = await db.IdentityChecks.CountAsync(cancellationToken) + 1;
                var records = await db.IdentityRecords.AsNoTracking()
                    .Where(record => record.RemovedAt == null)
                    .OrderBy(record => record.Id)
                    .ToListAsync(cancellationToken);
                var reference = IdentityCheck.ReferenceOf(world.WorldId, number);
                var answer = new IdentityCheckAnswer(
                    reference, IdentityCheckRules.Results(records, firstName, familyName, dateOfBirth, document));
                check = IdentityCheck.Answered(
                    checkId, hash, firstName, middleNames, familyName, dateOfBirth, document?.Type, document?.IssuingCountry,
                    document is null ? null : IdentityCheckRules.Mask(document.Number), reference,
                    JsonSerializer.Serialize(answer, Json), realNow, world.Now(realNow));
                db.IdentityChecks.Add(check);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
            return Results.Content(check!.Answer, "application/json");
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var winner = await db.IdentityChecks.AsNoTracking().SingleOrDefaultAsync(row => row.CheckId == checkId, cancellationToken);
            return winner is null ? Results.StatusCode(StatusCodes.Status409Conflict) : Replay(winner, hash);
        }
    }

    /// <summary>R40: the same body → the stored answer; another → 409.</summary>
    private static IResult Replay(IdentityCheck known, byte[] hash) =>
        known.BodyHash.AsSpan().SequenceEqual(hash)
            ? Results.Content(known.Answer, "application/json")
            : Results.StatusCode(StatusCodes.Status409Conflict);
}

/// <summary>The lock every write on the provider's checks and records holds until its transaction ends, so numbers
/// follow the order the writes happen in.</summary>
public static class IdentityCheckBook
{
    public static Task LockAsync(SimulatorDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("SELECT 1 FROM [IdentityCheckSettings] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = 1", cancellationToken);
}

public sealed record IdentityCheckRequest(
    string? CheckId,
    string? FirstName,
    string? MiddleNames,
    string? FamilyName,
    string? DateOfBirth,
    IdentityCheckRequestDocument? Document);

public sealed record IdentityCheckRequestDocument(string? Type, string? IssuingCountry, string? Number, string? ExpiryDate);
