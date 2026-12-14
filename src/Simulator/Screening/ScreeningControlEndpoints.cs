using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Control;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Worlds;

namespace MyWealthV2.Simulator.Screening;

/// <summary>Due-diligence-screening R47, R51, R54: the screening provider on the control surface.</summary>
public static class ScreeningControlEndpoints
{
    public static RouteGroupBuilder MapScreeningControlEndpoints(this RouteGroupBuilder control)
    {
        var screening = control.MapGroup("/screening").WithTags("Screening");
        screening.MapGet("", GetStateAsync);
        screening.MapGet("/entries", GetEntriesAsync);
        screening.MapPost("/entries", AddEntryAsync);
        screening.MapPost("/entries/{id}/remove", RemoveEntryAsync);
        screening.MapGet("/checks", GetChecksAsync);
        screening.MapPost("/mode", SetModeAsync);
        return control;
    }

    private static async Task<IResult> GetStateAsync(SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var settings = await db.ScreeningSettings.AsNoTracking().SingleAsync(cancellationToken);
        return Results.Ok(new ScreeningStateItem(
            settings.Mode.ToString(),
            await db.ScreeningEntries.CountAsync(entry => entry.RemovedAt == null, cancellationToken),
            await db.ScreeningChecks.CountAsync(cancellationToken)));
    }

    private static async Task<IResult> GetEntriesAsync(SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var entries = await db.ScreeningEntries.AsNoTracking().OrderBy(entry => entry.Id).ToListAsync(cancellationToken);
        return Results.Ok(new ScreeningEntryList(entries.Select(Item).ToList()));
    }

    /// <summary>R47: adds an entry; it is not changed afterwards.</summary>
    public static async Task<IResult> AddEntryAsync(AddScreeningEntryRequest body, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        if (!ScreeningRules.TryParseKind(body.Kind, out var kind))
        {
            return ControlEndpoints.Refused("Kind", "kind must be PoliticallyExposedPerson or Sanctions.");
        }

        if (!ScreeningRules.IsName(body.FamilyName, required: true) || !ScreeningRules.IsName(body.FirstName, required: false))
        {
            return ControlEndpoints.Refused("FamilyName", "familyName is required, and a name is at most 100 characters.");
        }

        if (!ScreeningRules.TryParseDay(body.DateOfBirth, out var dateOfBirth))
        {
            return ControlEndpoints.Refused("DateOfBirth", "dateOfBirth must be a day as yyyy-MM-dd, or null.");
        }

        if (!ScreeningRules.IsCountry(body.Country))
        {
            return ControlEndpoints.Refused("Country", "country must be two upper-case letters, or null.");
        }

        if (!ScreeningRules.IsText(body.ListName, ScreeningRules.ListNameMaxLength, required: true)
            || !ScreeningRules.IsText(body.Detail, ScreeningRules.DetailMaxLength, required: false))
        {
            return ControlEndpoints.Refused("ListName", "listName is required and at most 200 characters; a detail is at most 1000.");
        }

        var realNow = time.GetUtcNow();
        ScreeningEntry? entry = null;
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(http.RequestAborted);
            await ScreeningBook.LockAsync(db, http.RequestAborted);
            var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
            var number = await db.ScreeningEntries.CountAsync(http.RequestAborted) + 1;
            entry = ScreeningEntry.Add(
                ScreeningEntry.IdOf(world.WorldId, number), kind, ScreeningRules.Clean(body.FirstName), ScreeningRules.Clean(body.FamilyName)!,
                dateOfBirth, body.Country, ScreeningRules.Clean(body.ListName)!, ScreeningRules.Clean(body.Detail), world.Now(realNow));
            db.ScreeningEntries.Add(entry);
            Log(db, http, world, realNow, ControlActions.ScreeningEntryAdded, body);
            await db.SaveChangesAsync(http.RequestAborted);
            await transaction.CommitAsync(http.RequestAborted);
        });
        return Results.Created($"/control/screening/entries/{entry!.EntryId}", Item(entry));
    }

    /// <summary>R47: takes an entry off its list; later checks no longer return it.</summary>
    private static async Task<IResult> RemoveEntryAsync(string id, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        var entry = await db.ScreeningEntries.SingleOrDefaultAsync(row => row.EntryId == id, http.RequestAborted);
        if (entry is null)
        {
            return Results.NotFound();
        }

        if (entry.RemovedAt is not null)
        {
            return ControlEndpoints.Refused("Id", "The entry is removed already.");
        }

        var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        entry.Remove(world.Now(realNow));
        Log(db, http, world, realNow, ControlActions.ScreeningEntryRemoved, new { id });
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(Item(entry));
    }

    private static async Task<IResult> GetChecksAsync(int? page, int? pageSize, SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(pageSize ?? ControlEndpoints.DefaultPageSize, 1, ControlEndpoints.MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var total = await db.ScreeningChecks.CountAsync(cancellationToken);
        var rows = await db.ScreeningChecks.AsNoTracking()
            .OrderByDescending(check => check.ReceivedAt)
            .ThenByDescending(check => check.Id)
            .Skip((number - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        var items = rows.Select(check =>
        {
            using var answer = JsonDocument.Parse(check.Answer);
            return new ScreeningCheckItem(
                check.CheckId, check.FirstName, check.MiddleNames, check.FamilyName, check.DateOfBirth, check.Reference,
                answer.RootElement.GetProperty("hits").GetArrayLength(), answer.RootElement.GetProperty("more").GetBoolean(),
                check.ReceivedAt, check.SimulatorAt);
        }).ToList();
        return Results.Ok(new ScreeningCheckList(items, number, size, total));
    }

    /// <summary>R51: Answer, or Unavailable: the party route answers 503 after the credential check.</summary>
    public static async Task<IResult> SetModeAsync(ScreeningModeRequest body, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        if (!Enum.TryParse<ScreeningMode>(body.Mode, ignoreCase: false, out var mode) || !Enum.IsDefined(mode) || body.Mode != mode.ToString())
        {
            return ControlEndpoints.Refused("Mode", "mode must be Answer or Unavailable.");
        }

        var settings = await db.ScreeningSettings.SingleAsync(http.RequestAborted);
        settings.SetMode(mode);
        var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
        Log(db, http, world, time.GetUtcNow(), ControlActions.ScreeningModeChanged, body);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(new ScreeningStateItem(
            settings.Mode.ToString(),
            await db.ScreeningEntries.CountAsync(entry => entry.RemovedAt == null, http.RequestAborted),
            await db.ScreeningChecks.CountAsync(http.RequestAborted)));
    }

    private static ScreeningEntryItem Item(ScreeningEntry entry) => new(
        entry.EntryId, entry.Kind.ToString(), entry.FirstName, entry.FamilyName, entry.DateOfBirth, entry.Country, entry.ListName,
        entry.Detail, entry.AddedAt, entry.RemovedAt is not null, entry.RemovedAt);

    private static void Log(SimulatorDbContext db, HttpContext http, World world, DateTimeOffset realNow, string action, object body) =>
        db.ControlLog.Add(ControlLogEntry.Create(
            realNow, world.Now(realNow), ControlEndpoints.Actor(http.User), action,
            JsonSerializer.Serialize(body, body.GetType(), ControlEndpoints.DetailJson)));
}

public sealed record AddScreeningEntryRequest(
    string? Kind,
    string? FamilyName,
    string? FirstName,
    string? DateOfBirth,
    string? Country,
    string? ListName,
    string? Detail);

public sealed record ScreeningModeRequest(string? Mode);

public sealed record ScreeningStateItem(string Mode, int Entries, int Checks);

public sealed record ScreeningEntryItem(
    string Id,
    string Kind,
    string? FirstName,
    string FamilyName,
    DateOnly? DateOfBirth,
    string? Country,
    string ListName,
    string? Detail,
    DateTimeOffset AddedAt,
    bool Removed,
    DateTimeOffset? RemovedAt);

public sealed record ScreeningEntryList(IReadOnlyList<ScreeningEntryItem> Items);

public sealed record ScreeningCheckItem(
    string CheckId,
    string? FirstName,
    string? MiddleNames,
    string FamilyName,
    DateOnly DateOfBirth,
    string Reference,
    int Hits,
    bool More,
    DateTimeOffset ReceivedAt,
    DateTimeOffset SimulatorAt);

public sealed record ScreeningCheckList(IReadOnlyList<ScreeningCheckItem> Items, int Page, int PageSize, int TotalCount);
