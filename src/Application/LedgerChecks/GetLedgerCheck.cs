using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>Ledger-check R1, R24–R27; tenant-admin-ledger-reads R1, R6–R8. <paramref name="AccountId"/> is the raw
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

public class GetLedgerCheckQueryHandler(IApplicationDbContext db, ILedgerChecks checks, ICurrentUser currentUser)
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

        // R25: only what does not agree is listed.
        var holdings = read.Holdings
            .Where(row => row.Check.Status != HoldingCheckStatus.Agrees || !row.Check.ProjectionAgrees)
            .ToList();
        var below = read.Accounts.Where(row => row.Walk.FirstBelowZero is not null).ToList();

        var accountIds = holdings.Select(row => row.AccountId).Concat(below.Select(row => row.AccountId)).Distinct().ToList();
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

        return new LedgerCheckDto(
            tenant.PublicId,
            accountPublicId,
            read.ReadAt,
            new LedgerCheckCountsDto(read.Holdings.Count, read.Accounts.Count),
            holdingItems.Count == 0 && accountItems.Count == 0,
            holdingItems,
            accountItems);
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
