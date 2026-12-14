using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R18, R19: what a run of the send step did. <see cref="Stopped"/>: it left screenings for the next run after
/// three outages in a row.</summary>
public sealed record ScreeningSendOutcome(int Answered, int Failed, bool Stopped);

/// <summary>
/// Due-diligence-screening R18 to R21, R23: the send step of <c>screening-sync:{connection}</c>. It sends every
/// <c>Pending</c> screening of the connection, oldest first, at most 200 in a run: it records the attempt and commits,
/// calls the port, and stores the answer in one transaction before it is used (ADR 0021 rule 7). The call carries the
/// screening's PublicId, the name and the date of birth, and nothing else. It logs ids and failure kinds only (R57).
/// </summary>
public class SendScreenings(
    IApplicationDbContext db,
    IScreeningChecks checks,
    TimeProvider time,
    ILogger<SendScreenings> logger)
{
    public const int MaxPerRun = 200;

    /// <summary>R19: the sends in a row that fail as an outage before a run spares the provider.</summary>
    public const int OutagesToStop = 3;

    public async Task<ScreeningSendOutcome> RunAsync(string connection, CancellationToken cancellationToken = default)
    {
        // R18: a screening of a disabled Tenant gets no first attempt; one that has an attempt is sent again.
        var due = await db.DueDiligenceScreenings.IgnoreQueryFilters()
            .Where(screening => screening.Connection == connection && screening.Status == ScreeningStatus.Pending)
            .Join(db.Tenants.IgnoreQueryFilters(), screening => screening.TenantId, tenant => tenant.Id,
                (screening, tenant) => new { screening.Id, screening.RequestedAt, screening.Attempts, tenant.IsActive })
            .Where(row => row.IsActive || row.Attempts > 0)
            .OrderBy(row => row.RequestedAt)
            .ThenBy(row => row.Id)
            .Select(row => row.Id)
            .Take(MaxPerRun)
            .ToListAsync(cancellationToken);

        int answered = 0, failed = 0, outages = 0;
        for (var index = 0; index < due.Count; index++)
        {
            if (outages >= OutagesToStop)
            {
                return new ScreeningSendOutcome(answered, failed, Stopped: true);
            }

            var failure = await SendAsync(connection, due[index], cancellationToken);
            db.ClearTrackedChanges();
            switch (failure)
            {
                case null:
                    answered++;
                    outages = 0;
                    break;
                case { } kind:
                    failed++;
                    outages = kind is ScreeningFailure.Unreachable or ScreeningFailure.Timeout or ScreeningFailure.Unavailable
                        ? outages + 1
                        : 0;
                    break;
            }
        }

        return new ScreeningSendOutcome(answered, failed, Stopped: false);
    }

    /// <summary>Sends one screening; null when it was answered and stored, or left as it was.</summary>
    private async Task<ScreeningFailure?> SendAsync(string connection, int id, CancellationToken cancellationToken)
    {
        var screening = await db.DueDiligenceScreenings.IgnoreQueryFilters().SingleAsync(row => row.Id == id, cancellationToken);
        if (screening.Status != ScreeningStatus.Pending)
        {
            return null;
        }

        // R18: the attempt is committed before the call.
        screening.RecordAttempt(time.GetUtcNow());
        if (!await TrySaveAsync(cancellationToken))
        {
            return null;
        }

        var particulars = screening.Particulars;
        var result = await checks.ScreenAsync(
            connection,
            new ScreeningCheck(screening.PublicId, particulars.FirstName, particulars.MiddleNames, particulars.FamilyName, particulars.DateOfBirth),
            cancellationToken);
        var stored = result.Answer is { } answer ? StorableAnswer.Read(answer) : null;
        var failure = result.Failure ?? (stored is null ? ScreeningFailure.InvalidAnswer : null);
        if (failure is { } kind)
        {
            screening.Fail(kind);
            await TrySaveAsync(cancellationToken);
            await RecordStateAsync(connection, state => state.Failed(kind, time.GetUtcNow()), cancellationToken);
            logger.LogWarning(
                "Screening {ScreeningId} on connection {Connection} was not answered: {Failure}.",
                screening.PublicId, connection, kind);
            return kind;
        }

        await StoreAsync(screening, stored!, cancellationToken);
        await RecordStateAsync(connection, state => state.Succeeded(time.GetUtcNow()), cancellationToken);
        return null;
    }

    /// <summary>R21: the screening becomes Answered, and each hit of the answer is a result tied to a hit of the party,
    /// in one transaction. The screening's RowVersion guards it; a conflict leaves it for the next run.</summary>
    private async Task StoreAsync(DueDiligenceScreening screening, StoredAnswer stored, CancellationToken cancellationToken)
    {
        var at = time.GetUtcNow();
        var outsideIds = stored.Hits.Select(hit => hit.OutsideId).ToList();
        var existing = await db.ScreeningHits.IgnoreQueryFilters()
            .Include(hit => hit.Results)
            .Include(hit => hit.Actions)
            .Where(hit => hit.PartyId == screening.PartyId
                          && hit.Connection == screening.Connection
                          && hit.OutsideId != null
                          && outsideIds.Contains(hit.OutsideId))
            .ToDictionaryAsync(hit => hit.OutsideId!, cancellationToken);
        var latestIds = existing.Values.Select(hit => hit.LatestScreeningId).Distinct().ToList();
        var previous = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => latestIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Particulars, cancellationToken);
        screening.Answer(stored.Reference, stored.More, at);
        foreach (var (outsideId, entry) in stored.Hits)
        {
            // R31: an entry the party has a hit of gets a new result, not a second hit.
            if (existing.TryGetValue(outsideId, out var seen))
            {
                seen.SeenAgain(screening, entry, previous[seen.LatestScreeningId], at);
                continue;
            }

            var hit = ScreeningHit.Open(screening, outsideId, entry, at);
            hit.CreatedBy = SystemActor.Name;
            db.ScreeningHits.Add(hit);
        }

        try
        {
            await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("Screening {ScreeningId} changed while its answer was stored; the next run sees it.", screening.PublicId);
        }
    }

    private async Task RecordStateAsync(string connection, Action<ScreeningConnectionState> record, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var state = await db.ScreeningConnectionStates.SingleOrDefaultAsync(row => row.Connection == connection, cancellationToken);
        if (state is null)
        {
            state = ScreeningConnectionState.Start(connection);
            db.ScreeningConnectionStates.Add(state);
        }

        record(state);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
