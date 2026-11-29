using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerChecks;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>
/// Ledger-replay R1, R27–R33: a ledger repair of a Tenant, one Account or one holding. The ids are the raw body values,
/// so that a value that is not a GUID is a 400 at its field.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RepairLedgerCommand : IRequest<RepairLedgerResultDto>
{
    public string? TenantId { get; init; }

    public string? AccountId { get; init; }

    public string? InstrumentId { get; init; }
}

/// <summary>R1, R27: <c>tenantId</c> is required; each id is a GUID; <c>instrumentId</c> needs <c>accountId</c>.</summary>
public class RepairLedgerCommandValidator : AbstractValidator<RepairLedgerCommand>
{
    public const string InstrumentWithoutAccountMessage = "accountId is required with instrumentId.";

    public RepairLedgerCommandValidator()
    {
        RuleFor(command => command.TenantId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("tenantId is required.")
            .Must(IsGuid).WithMessage("tenantId must be a GUID.");
        RuleFor(command => command.AccountId)
            .Must(value => value is null || IsGuid(value)).WithMessage("accountId must be a GUID.");
        RuleFor(command => command.InstrumentId)
            .Must(value => value is null || IsGuid(value)).WithMessage("instrumentId must be a GUID.");
        RuleFor(command => command.AccountId)
            .NotEmpty().When(command => command.InstrumentId is not null).WithMessage(InstrumentWithoutAccountMessage);
    }

    private static bool IsGuid(string? value) => Guid.TryParse(value, out _);
}

/// <summary>
/// R27–R33: finds the scope, takes the candidates from the ledger check, and for each Account with a candidate, in
/// ascending internal id, opens one database transaction, takes the Account lock and replays each candidate in
/// ascending internal Instrument id. An Account that fails fails the request; the Accounts before it stay rebuilt
/// (R30).
/// </summary>
public class RepairLedgerCommandHandler(
    IApplicationDbContext db, ILedgerChecks checks, ILedgerReplays replays, ICurrentUser currentUser)
    : IRequestHandler<RepairLedgerCommand, RepairLedgerResultDto>
{
    public async Task<RepairLedgerResultDto> Handle(RepairLedgerCommand request, CancellationToken cancellationToken)
    {
        // R1: a disabled Tenant is repaired like any other.
        var tenantPublicId = Guid.Parse(request.TenantId!);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == tenantPublicId, cancellationToken)
                     ?? throw new NotFoundException("Tenant", tenantPublicId);

        // R27: an Account or an Instrument of another Tenant is a 404, as a missing one is.
        Guid? accountPublicId = request.AccountId is null ? null : Guid.Parse(request.AccountId);
        Guid? instrumentPublicId = request.InstrumentId is null ? null : Guid.Parse(request.InstrumentId);
        int? accountId = null;
        int? instrumentId = null;
        if (accountPublicId is { } account)
        {
            accountId = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                            .Where(row => row.TenantId == tenant.Id && row.PublicId == account)
                            .Select(row => (int?)row.Id)
                            .SingleOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException("Account", account);
        }

        if (instrumentPublicId is { } instrument)
        {
            instrumentId = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                               .Where(row => row.TenantId == tenant.Id && row.PublicId == instrument)
                               .Select(row => (int?)row.Id)
                               .SingleOrDefaultAsync(cancellationToken)
                           ?? throw new NotFoundException("Instrument", instrument);
        }

        // R28: the candidates come from one read of the check; the decision is made again under the lock (R16).
        var read = await checks.CheckAsync(tenant.Id, accountId, cancellationToken);
        var holdings = read.Holdings.Where(row => instrumentId is null || row.InstrumentId == instrumentId).ToList();
        var candidates = holdings
            .Where(row => row.Check.Status != HoldingCheckStatus.Agrees || !row.Check.ProjectionAgrees)
            .ToList();

        var ranBy = currentUser.Person?.Id;
        var outcomes = new List<(int AccountId, int InstrumentId, LedgerReplayResult Result)>();
        foreach (var group in candidates.GroupBy(row => row.AccountId).OrderBy(group => group.Key))
        {
            // R29: one database transaction per Account, under its lock.
            var replayed = new List<(int AccountId, int InstrumentId, LedgerReplayResult Result)>();
            db.ClearTrackedChanges();
            await db.ExecuteInTransactionAsync(async token =>
            {
                replayed.Clear();
                await db.LockAccountAsync(group.Key, token);
                foreach (var candidate in group.OrderBy(row => row.InstrumentId))
                {
                    var result = await replays.ReplayHoldingAsync(
                        tenant.Id, group.Key, candidate.InstrumentId, LedgerReplayCause.Repair, ranBy, token);
                    replayed.Add((group.Key, candidate.InstrumentId, result));
                }
            }, cancellationToken);
            outcomes.AddRange(replayed);
        }

        db.ClearTrackedChanges();
        return await ResultAsync(tenant, accountPublicId, instrumentPublicId, holdings.Count, outcomes, cancellationToken);
    }

    /// <summary>R33: the rebuilt holdings and the candidates that were not rebuilt, sorted as ledger-check R27.</summary>
    private async Task<RepairLedgerResultDto> ResultAsync(
        Tenant tenant,
        Guid? accountPublicId,
        Guid? instrumentPublicId,
        int checkedCount,
        IReadOnlyList<(int AccountId, int InstrumentId, LedgerReplayResult Result)> outcomes,
        CancellationToken cancellationToken)
    {
        var accountIds = outcomes.Select(row => row.AccountId).Distinct().ToList();
        var accounts = await (
                from account in db.Accounts.IgnoreQueryFilters().AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                where account.TenantId == tenant.Id && accountIds.Contains(account.Id)
                select new
                {
                    account.Id,
                    Ref = new LedgerCheckAccountRefDto(
                        account.PublicId, account.Name, customer.PublicId, account.CustodyMode.ToString(), account.Currency.Trim())
                })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);
        var instrumentIds = outcomes.Select(row => row.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && instrumentIds.Contains(row.Id))
            .Select(row => new { row.Id, Ref = new LedgerCheckInstrumentRefDto(row.PublicId, row.Symbol, row.Name, row.QuoteCurrency.Trim()) })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);

        var sorted = outcomes
            .OrderBy(row => accounts[row.AccountId].Name, StringComparer.Ordinal)
            .ThenBy(row => row.AccountId)
            .ThenBy(row => instruments[row.InstrumentId].Symbol, StringComparer.Ordinal)
            .ThenBy(row => row.InstrumentId)
            .ToList();
        var rebuilt = sorted
            .Where(row => row.Result.Record is not null)
            .Select(row =>
            {
                var record = row.Result.Record!;
                return new RebuiltHoldingDto(
                    record.PublicId,
                    accounts[row.AccountId],
                    instruments[row.InstrumentId],
                    record.Quantity,
                    record.CostCurrency,
                    record.CostBefore,
                    record.CostAfter,
                    record.RestatedLegs);
            })
            .ToList();
        var notRebuilt = sorted
            .Where(row => row.Result.Plan.Outcome is HoldingRebuildOutcome.Fault or HoldingRebuildOutcome.Unbalanced)
            .Select(row => new NotRebuiltHoldingDto(
                accounts[row.AccountId],
                instruments[row.InstrumentId],
                row.Result.Plan.Outcome.ToString(),
                row.Result.Plan.Check.Walk.Fault is { } fault
                    ? new LedgerWalkFaultDto(fault.Kind.ToString(), fault.Sequence, fault.Leg.TransactionPublicId, fault.Leg.BookedAt)
                    : null))
            .ToList();

        return new RepairLedgerResultDto(
            tenant.PublicId,
            accountPublicId,
            instrumentPublicId,
            checkedCount,
            checkedCount - rebuilt.Count - notRebuilt.Count,
            rebuilt,
            notRebuilt);
    }
}
