using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>Ledger-check R1, R24–R27; tenant-admin-ledger-reads R1, R6–R8; fund-units R19. <paramref name="AccountId"/> is the raw
/// query value, so that a value that is not a GUID is a 400 on <c>errors.AccountId</c>.</summary>
[Authorize(Policy = Policies.LedgerCheckRead)]
public record GetLedgerCheckQuery(Guid TenantId, string? AccountId) : IRequest<LedgerCheckDto>;

public class GetLedgerCheckQueryValidator : AbstractValidator<GetLedgerCheckQuery>
{
    public GetLedgerCheckQueryValidator()
    {
        RuleFor(query => query.AccountId)
            .Must(value => value is null || Guid.TryParse(value, out _))
            .WithMessage("accountId must be a GUID.");
    }
}

public class GetLedgerCheckQueryHandler(
    IApplicationDbContext db, ILedgerChecks checks, ICheckUnitRegister registers, ICurrentUser currentUser)
    : IRequestHandler<GetLedgerCheckQuery, LedgerCheckDto>
{
    public async Task<LedgerCheckDto> Handle(GetLedgerCheckQuery request, CancellationToken cancellationToken)
    {
        // R1: a SystemAdmin reads any Tenant, a disabled one too. Tenant-admin-ledger-reads R6: any other caller reads
        // the own Tenant only, and another Tenant's id is answered as one that does not exist.
        var tenants = db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(row => row.PublicId == request.TenantId);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            tenants = tenants.Where(row => row.Id == currentUser.TenantId);
        }

        var tenant = await tenants.SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException("Tenant", request.TenantId);

        // R24: an Account of another Tenant is a 404, as a missing one is.
        int? accountId = null;
        Guid? accountPublicId = null;
        if (request.AccountId is not null)
        {
            var id = Guid.Parse(request.AccountId);
            accountId = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                            .Where(row => row.TenantId == tenant.Id && row.PublicId == id)
                            .Select(row => (int?)row.Id)
                            .SingleOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException("Account", id);
            accountPublicId = id;
        }

        var read = await checks.CheckAsync(tenant.Id, accountId, cancellationToken);

        // Fund-units R19: every fund with a unit is compared, for one Account when one is asked for.
        var compared = await registers.CheckAsync(tenant.Id, managedFundId: null, accountId, cancellationToken);
        var differences = compared.SelectMany(row => row.Differences.Select(difference => (row.ManagedFundId, row.InstrumentId, difference))).ToList();

        // R25: only what does not agree is listed.
        var holdings = read.Holdings
            .Where(row => row.Check.Status != HoldingCheckStatus.Agrees || !row.Check.ProjectionAgrees)
            .ToList();
        var below = read.Accounts.Where(row => row.Walk.FirstBelowZero is not null).ToList();

        var accountIds = holdings.Select(row => row.AccountId)
            .Concat(below.Select(row => row.AccountId))
            .Concat(differences.Select(row => row.difference.AccountId))
            .Distinct().ToList();
        var accounts = await LedgerAccountRefs.ReadAsync(db, tenant.Id, accountIds, cancellationToken);
        var instrumentIds = holdings.Select(row => row.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && instrumentIds.Contains(row.Id))
            .Select(row => new { row.Id, Ref = new LedgerCheckInstrumentRefDto(row.PublicId, row.Symbol, row.Name, row.QuoteCurrency.Trim()) })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);

        // R27: by the Account's name, then its id, then the Instrument's symbol, then its id.
        var holdingItems = holdings
            .OrderBy(row => accounts[row.AccountId].Name, StringComparer.Ordinal)
            .ThenBy(row => row.AccountId)
            .ThenBy(row => instruments[row.InstrumentId].Symbol, StringComparer.Ordinal)
            .ThenBy(row => row.InstrumentId)
            .Select(row => Holding(accounts[row.AccountId], instruments[row.InstrumentId], row.Check))
            .ToList();
        var accountItems = below
            .OrderBy(row => accounts[row.AccountId].Name, StringComparer.Ordinal)
            .ThenBy(row => row.AccountId)
            .Select(row => new LedgerCheckAccountDto(accounts[row.AccountId], row.Walk.Balance, CashStep(row.Walk.FirstBelowZero!)))
            .ToList();

        var registerItems = await UnitRegistersAsync(tenant.Id, differences, accounts, cancellationToken);

        return new LedgerCheckDto(
            tenant.PublicId,
            accountPublicId,
            read.ReadAt,
            new LedgerCheckCountsDto(read.Holdings.Count, read.Accounts.Count, compared.Count),
            holdingItems.Count == 0 && accountItems.Count == 0 && registerItems.Count == 0,
            holdingItems,
            accountItems,
            registerItems);
    }

    /// <summary>Fund-units R19: by the name of the fund, then as the Accounts.</summary>
    private async Task<IReadOnlyList<LedgerCheckUnitRegisterDto>> UnitRegistersAsync(
        int tenantId,
        List<(int ManagedFundId, int InstrumentId, UnitRegisterDifference Difference)> differences,
        Dictionary<int, LedgerCheckAccountRefDto> accounts,
        CancellationToken cancellationToken)
    {
        if (differences.Count == 0)
        {
            return [];
        }

        var units = await (
                from unit in db.Instruments.IgnoreQueryFilters().AsNoTracking()
                join fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking() on unit.ManagedFundId equals fund.Id
                where unit.TenantId == tenantId && fund.TenantId == tenantId
                select new
                {
                    unit.Id,
                    Fund = new LedgerCheckManagedFundRefDto(fund.PublicId, fund.Name),
                    Unit = new LedgerCheckUnitRefDto(unit.PublicId, unit.Symbol)
                })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        return differences
            .OrderBy(row => units[row.InstrumentId].Fund.Name, StringComparer.Ordinal)
            .ThenBy(row => row.ManagedFundId)
            .ThenBy(row => accounts[row.Difference.AccountId].Name, StringComparer.Ordinal)
            .ThenBy(row => row.Difference.AccountId)
            .Select(row => new LedgerCheckUnitRegisterDto(
                units[row.InstrumentId].Fund,
                units[row.InstrumentId].Unit,
                accounts[row.Difference.AccountId],
                row.Difference.RegisterUnits,
                row.Difference.HoldingQuantity,
                row.Difference.Difference))
            .ToList();
    }

    private static LedgerCheckHoldingDto Holding(
        LedgerCheckAccountRefDto account, LedgerCheckInstrumentRefDto instrument, HoldingCheck check) =>
        new(
            account,
            instrument,
            check.Status.ToString(),
            new LedgerFigureDto(check.Legs.Quantity, check.Legs.Cost),
            check.Projection is { } projection ? new LedgerFigureDto(projection.Quantity, projection.Cost) : null,
            check.ProjectionAgrees,
            new LedgerFigureDto(check.Walk.Quantity, check.Walk.Cost),
            check.CostDifference,
            check.DifferingLegs,
            check.Walk.LeftOut,
            check.Walk.Fault is { } fault
                ? new LedgerWalkFaultDto(fault.Kind.ToString(), fault.Sequence, fault.Leg.TransactionPublicId, fault.Leg.BookedAt)
                : null,
            check.Walk.Steps
                .Select(step => new LedgerWalkStepDto(
                    step.Sequence,
                    step.Leg.TransactionPublicId,
                    step.Leg.BookedAt,
                    step.Leg.Type.ToString(),
                    step.Releases,
                    step.Leg.Quantity,
                    step.Leg.Cost,
                    step.ExpectedCost,
                    step.Differs,
                    step.QuantityAfter,
                    step.CostAfter))
                .ToList());

    private static LedgerCashStepDto CashStep(CashStep step) =>
        new(step.TransactionPublicId, step.BookedAt, step.Type.ToString(), step.Amount, step.BalanceAfter);
}
