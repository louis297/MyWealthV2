using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R18, R19: what a run of the send step did. <see cref="Stopped"/>: it left checks for the next run after
/// three outages in a row.</summary>
public sealed record IdentityCheckSendOutcome(int Answered, int Failed, bool Stopped);

/// <summary>
/// Due-diligence-identity-checks R18 to R22: the send step of <c>identity-check-sync:{connection}</c>. It sends every
/// <c>Pending</c> check of the connection, oldest first, at most 200 in a run: it records the attempt and commits,
/// calls the port, and stores the answer in one transaction before it is used (ADR 0021 rule 7). The call carries the
/// check's PublicId, the name and the date of birth it kept and the document it names, and nothing else. It logs ids
/// and failure kinds only (R46).
/// </summary>
public class SendIdentityChecks(
    IApplicationDbContext db,
    IIdentityChecks checks,
    TimeProvider time,
    ILogger<SendIdentityChecks> logger)
{
    public const int MaxPerRun = 200;

    /// <summary>R19: the sends in a row that fail as an outage before a run spares the provider.</summary>
    public const int OutagesToStop = 3;

    public async Task<IdentityCheckSendOutcome> RunAsync(string connection, CancellationToken cancellationToken = default)
    {
        // R18: a check of a disabled Tenant gets no first attempt; one that has an attempt is sent again.
        var due = await db.DueDiligenceIdentityChecks.IgnoreQueryFilters()
            .Where(check => check.Connection == connection && check.Status == IdentityCheckStatus.Pending)
            .Join(db.Tenants.IgnoreQueryFilters(), check => check.TenantId, tenant => tenant.Id,
                (check, tenant) => new { check.Id, check.RequestedAt, check.Attempts, tenant.IsActive })
            .Where(row => row.IsActive || row.Attempts > 0)
            .OrderBy(row => row.RequestedAt)
            .ThenBy(row => row.Id)
            .Select(row => row.Id)
            .Take(MaxPerRun)
            .ToListAsync(cancellationToken);

        int answered = 0, failed = 0, outages = 0;
        foreach (var id in due)
        {
            if (outages >= OutagesToStop)
            {
                return new IdentityCheckSendOutcome(answered, failed, Stopped: true);
            }

            var failure = await SendAsync(connection, id, cancellationToken);
            db.ClearTrackedChanges();
            switch (failure)
            {
                case null:
                    answered++;
                    outages = 0;
                    break;
                case { } kind:
                    failed++;
                    outages = kind is IdentityCheckFailure.Unreachable or IdentityCheckFailure.Timeout or IdentityCheckFailure.Unavailable
                        ? outages + 1
                        : 0;
                    break;
            }
        }

        return new IdentityCheckSendOutcome(answered, failed, Stopped: false);
    }

    /// <summary>Sends one check; null when it was answered and stored, or left as it was.</summary>
    private async Task<IdentityCheckFailure?> SendAsync(string connection, int id, CancellationToken cancellationToken)
    {
        var check = await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().SingleAsync(row => row.Id == id, cancellationToken);
        if (check.Status != IdentityCheckStatus.Pending)
        {
            return null;
        }

        // R18: the attempt is committed before the call.
        check.RecordAttempt(time.GetUtcNow());
        if (!await TrySaveAsync(cancellationToken))
        {
            return null;
        }

        var result = await checks.CheckAsync(connection, await QuestionAsync(check, cancellationToken), cancellationToken);
        var stored = result.Answer is { } answer ? StorableIdentityAnswer.Read(answer, check.DocumentId is not null) : null;
        var failure = result.Failure ?? (stored is null ? IdentityCheckFailure.InvalidAnswer : null);
        if (failure is { } kind)
        {
            check.Fail(kind);
            await TrySaveAsync(cancellationToken);
            await RecordStateAsync(connection, state => state.Failed(kind, time.GetUtcNow()), cancellationToken);
            logger.LogWarning(
                "Identity check {CheckId} on connection {Connection} was not answered: {Failure}.",
                check.PublicId, connection, kind);
            return kind;
        }

        // R21: the answer is written in one transaction; the check's RowVersion guards it, so an answer for a check
        // that was cancelled meanwhile is dropped.
        check.Answer(stored!.Reference, stored.Results, time.GetUtcNow());
        try
        {
            await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("Identity check {CheckId} changed while its answer was stored; the answer is dropped.", check.PublicId);
        }

        await RecordStateAsync(connection, state => state.Succeeded(time.GetUtcNow()), cancellationToken);
        return null;
    }

    /// <summary>R18: the check id, the name and the date of birth it kept, and the type, the country, the number and
    /// the expiry date of its document as the record holds them. A document that a pending check names is not removed
    /// (R26), so it holds its number.</summary>
    private async Task<IdentityCheckQuestion> QuestionAsync(DueDiligenceIdentityCheck check, CancellationToken cancellationToken)
    {
        IdentityCheckQuestionDocument? document = null;
        if (check.DocumentId is { } documentId)
        {
            var row = await db.IdentityDocuments.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.Id == documentId)
                .Select(row => new { row.Type, row.IssuingCountry, row.Number, row.ExpiryDate })
                .SingleAsync(cancellationToken);
            document = new IdentityCheckQuestionDocument(row.Type.ToString(), row.IssuingCountry, row.Number ?? string.Empty, row.ExpiryDate);
        }

        var particulars = check.Particulars;
        return new IdentityCheckQuestion(
            check.PublicId, particulars.FirstName, particulars.MiddleNames, particulars.FamilyName, particulars.DateOfBirth, document);
    }

    private async Task RecordStateAsync(
        string connection, Action<IdentityCheckConnectionState> record, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var state = await db.IdentityCheckConnectionStates.SingleOrDefaultAsync(row => row.Connection == connection, cancellationToken);
        if (state is null)
        {
            state = IdentityCheckConnectionState.Start(connection);
            db.IdentityCheckConnectionStates.Add(state);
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
