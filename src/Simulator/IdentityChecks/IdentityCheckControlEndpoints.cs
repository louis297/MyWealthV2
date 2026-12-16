using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Control;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Worlds;

namespace MyWealthV2.Simulator.IdentityChecks;

/// <summary>Due-diligence-identity-checks R36, R41, R43: the identity check provider on the control surface.</summary>
public static class IdentityCheckControlEndpoints
{
    public static RouteGroupBuilder MapIdentityCheckControlEndpoints(this RouteGroupBuilder control)
    {
        var identityChecks = control.MapGroup("/identity-checks").WithTags("Identity checks");
        identityChecks.MapGet("", GetStateAsync);
        identityChecks.MapGet("/records", GetRecordsAsync);
        identityChecks.MapPost("/records", AddRecordAsync);
        identityChecks.MapPost("/records/{id}/remove", RemoveRecordAsync);
        identityChecks.MapGet("/checks", GetChecksAsync);
        identityChecks.MapPost("/mode", SetModeAsync);
        return control;
    }

    private static async Task<IResult> GetStateAsync(SimulatorDbContext db, CancellationToken cancellationToken) =>
        Results.Ok(await StateAsync(db, cancellationToken));

    private static async Task<IdentityCheckStateItem> StateAsync(SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var settings = await db.IdentityCheckSettings.AsNoTracking().SingleAsync(cancellationToken);
        var held = db.IdentityRecords.Where(record => record.RemovedAt == null);
        return new IdentityCheckStateItem(
            settings.Mode.ToString(),
            await held.CountAsync(cancellationToken),
            await held.Select(record => record.Source).Distinct().CountAsync(cancellationToken),
            await db.IdentityChecks.CountAsync(cancellationToken));
    }

    private static async Task<IResult> GetRecordsAsync(SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var records = await db.IdentityRecords.AsNoTracking().OrderBy(record => record.Id).ToListAsync(cancellationToken);
        return Results.Ok(new IdentityRecordList(records.Select(Item).ToList()));
    }

    /// <summary>R36: adds a record; it is not changed afterwards.</summary>
    public static async Task<IResult> AddRecordAsync(AddIdentityRecordRequest body, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        if (!IdentityCheckRules.IsText(body.Source, IdentityCheckRules.SourceMaxLength, required: true))
        {
            return ControlEndpoints.Refused("Source", "source is required and at most 200 characters.");
        }

        if (!IdentityCheckRules.IsText(body.FamilyName, IdentityCheckRules.NameMaxLength, required: true)
            || !IdentityCheckRules.IsText(body.FirstName, IdentityCheckRules.NameMaxLength, required: false))
        {
            return ControlEndpoints.Refused("FamilyName", "familyName is required, and a name is at most 100 characters.");
        }

        if (body.DateOfBirth is null || !IdentityCheckRules.TryParseDay(body.DateOfBirth, out var dateOfBirth))
        {
            return ControlEndpoints.Refused("DateOfBirth", "dateOfBirth is required as a day as yyyy-MM-dd.");
        }

        if (!IdentityCheckRules.IsDocument(body.DocumentType, body.IssuingCountry, body.DocumentNumber))
        {
            return ControlEndpoints.Refused(
                "DocumentType", "documentType, issuingCountry (two upper-case letters) and documentNumber are given together, or none.");
        }

        if (!IdentityCheckRules.IsText(body.Detail, IdentityCheckRules.DetailMaxLength, required: false))
        {
            return ControlEndpoints.Refused("Detail", "detail is at most 500 characters.");
        }

        var realNow = time.GetUtcNow();
        IdentityRecord? record = null;
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(http.RequestAborted);
            await IdentityCheckBook.LockAsync(db, http.RequestAborted);
            var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
            var number = await db.IdentityRecords.CountAsync(http.RequestAborted) + 1;
            record = IdentityRecord.Add(
                IdentityRecord.IdOf(world.WorldId, number),
                IdentityCheckRules.Clean(body.Source)!,
                IdentityCheckRules.Clean(body.FirstName),
                IdentityCheckRules.Clean(body.FamilyName)!,
                dateOfBirth!.Value,
                IdentityCheckRules.Clean(body.DocumentType),
                IdentityCheckRules.Clean(body.IssuingCountry),
                IdentityCheckRules.Clean(body.DocumentNumber),
                IdentityCheckRules.Clean(body.Detail),
                world.Now(realNow));
            db.IdentityRecords.Add(record);
            Log(db, http, world, realNow, ControlActions.IdentityRecordAdded, body);
            await db.SaveChangesAsync(http.RequestAborted);
            await transaction.CommitAsync(http.RequestAborted);
        });
        return Results.Created($"/control/identity-checks/records/{record!.RecordId}", Item(record));
    }

    /// <summary>R36: takes a record off its source; later checks no longer read it.</summary>
    private static async Task<IResult> RemoveRecordAsync(string id, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        var record = await db.IdentityRecords.SingleOrDefaultAsync(row => row.RecordId == id, http.RequestAborted);
        if (record is null)
        {
            return Results.NotFound();
        }

        if (record.RemovedAt is not null)
        {
            return ControlEndpoints.Refused("Id", "The record is removed already.");
        }

        var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        record.Remove(world.Now(realNow));
        Log(db, http, world, realNow, ControlActions.IdentityRecordRemoved, new { id });
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(Item(record));
    }

    /// <summary>R41: the checks the provider answered, newest first, with the number masked.</summary>
    private static async Task<IResult> GetChecksAsync(int? page, int? pageSize, SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(pageSize ?? ControlEndpoints.DefaultPageSize, 1, ControlEndpoints.MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var total = await db.IdentityChecks.CountAsync(cancellationToken);
        var rows = await db.IdentityChecks.AsNoTracking()
            .OrderByDescending(check => check.ReceivedAt)
            .ThenByDescending(check => check.Id)
            .Skip((number - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        var items = rows.Select(check =>
        {
            using var answer = JsonDocument.Parse(check.Answer);
            return new IdentityCheckItem(
                check.CheckId, check.FirstName, check.MiddleNames, check.FamilyName, check.DateOfBirth, check.DocumentType,
                check.IssuingCountry, check.DocumentNumberMasked, check.Reference,
                answer.RootElement.GetProperty("results").GetArrayLength(), check.ReceivedAt, check.SimulatorAt);
        }).ToList();
        return Results.Ok(new IdentityCheckList(items, number, size, total));
    }

    /// <summary>R41: Answer, or Unavailable: the party route answers 503 after the credential check.</summary>
    public static async Task<IResult> SetModeAsync(IdentityCheckModeRequest body, HttpContext http, SimulatorDbContext db, TimeProvider time)
    {
        if (!Enum.TryParse<IdentityCheckMode>(body.Mode, ignoreCase: false, out var mode) || !Enum.IsDefined(mode)
            || body.Mode != mode.ToString())
        {
            return ControlEndpoints.Refused("Mode", "mode must be Answer or Unavailable.");
        }

        var settings = await db.IdentityCheckSettings.SingleAsync(http.RequestAborted);
        settings.SetMode(mode);
        var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
        Log(db, http, world, time.GetUtcNow(), ControlActions.IdentityCheckModeChanged, body);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(await StateAsync(db, http.RequestAborted));
    }

    private static IdentityRecordItem Item(IdentityRecord record) => new(
        record.RecordId, record.Source, record.FirstName, record.FamilyName, record.DateOfBirth, record.DocumentType,
        record.IssuingCountry, record.DocumentNumber, record.Detail, record.AddedAt, record.RemovedAt is not null, record.RemovedAt);

    private static void Log(SimulatorDbContext db, HttpContext http, World world, DateTimeOffset realNow, string action, object body) =>
        db.ControlLog.Add(ControlLogEntry.Create(
            realNow, world.Now(realNow), ControlEndpoints.Actor(http.User), action,
            JsonSerializer.Serialize(body, body.GetType(), ControlEndpoints.DetailJson)));
}

public sealed record AddIdentityRecordRequest(
    string? Source,
    string? FamilyName,
    string? FirstName,
    string? DateOfBirth,
    string? DocumentType,
    string? IssuingCountry,
    string? DocumentNumber,
    string? Detail);

public sealed record IdentityCheckModeRequest(string? Mode);

public sealed record IdentityCheckStateItem(string Mode, int Records, int Sources, int Checks);

public sealed record IdentityRecordItem(
    string Id,
    string Source,
    string? FirstName,
    string FamilyName,
    DateOnly DateOfBirth,
    string? DocumentType,
    string? IssuingCountry,
    string? DocumentNumber,
    string? Detail,
    DateTimeOffset AddedAt,
    bool Removed,
    DateTimeOffset? RemovedAt);

public sealed record IdentityRecordList(IReadOnlyList<IdentityRecordItem> Items);

public sealed record IdentityCheckItem(
    string CheckId,
    string? FirstName,
    string? MiddleNames,
    string FamilyName,
    DateOnly DateOfBirth,
    string? DocumentType,
    string? IssuingCountry,
    string? DocumentNumberMasked,
    string Reference,
    int Results,
    DateTimeOffset ReceivedAt,
    DateTimeOffset SimulatorAt);

public sealed record IdentityCheckList(IReadOnlyList<IdentityCheckItem> Items, int Page, int PageSize, int TotalCount);
