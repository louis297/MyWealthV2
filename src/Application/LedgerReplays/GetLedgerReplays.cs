using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerChecks;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>Ledger-replay R37, R39: the records of one Tenant, newest first. The ids are the raw query values, so that a
/// value that is not a GUID is a 400 at its field. Tenant-admin-ledger-reads R9: a TenantAdmin reads the own Tenant
/// and names none.</summary>
[Authorize(Policy = Policies.LedgerReplaysRead)]
public record GetLedgerReplaysQuery(
    int Page = 1,
    int PageSize = 20,
    string? TenantId = null,
    string? AccountId = null,
    string? InstrumentId = null) : IRequest<PagedList<LedgerReplayDto>>;

/// <summary>R1, R37: <c>tenantId</c> is required of a SystemAdmin; each id is a GUID; the page size is at most 100.
/// Tenant-admin-ledger-reads R9: any other caller may not send <c>tenantId</c>, not even the own Tenant's.</summary>
public class GetLedgerReplaysQueryValidator : AbstractValidator<GetLedgerReplaysQuery>
{
    public GetLedgerReplaysQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("tenantId is required.")
                .Must(IsGuid).WithMessage("tenantId must be a GUID.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("tenantId cannot be set; the tenant is the caller's.");
        });
        RuleFor(query => query.AccountId)
            .Must(value => value is null || IsGuid(value)).WithMessage("accountId must be a GUID.");
        RuleFor(query => query.InstrumentId)
            .Must(value => value is null || IsGuid(value)).WithMessage("instrumentId must be a GUID.");
    }

    private static bool IsGuid(string? value) => Guid.TryParse(value, out _);
}

public class GetLedgerReplaysQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetLedgerReplaysQuery, PagedList<LedgerReplayDto>>
{
    public async Task<PagedList<LedgerReplayDto>> Handle(GetLedgerReplaysQuery request, CancellationToken cancellationToken)
    {
        var tenant = await TenantAsync(request, cancellationToken);
        var query = db.LedgerReplays.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenant.Id);

        // R37: an Account or an Instrument of another Tenant is a 404, as a missing one is.
        if (request.AccountId is not null)
        {
            var accountPublicId = Guid.Parse(request.AccountId);
            var accountId = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                                .Where(row => row.TenantId == tenant.Id && row.PublicId == accountPublicId)
                                .Select(row => (int?)row.Id)
                                .SingleOrDefaultAsync(cancellationToken)
                            ?? throw new NotFoundException("Account", accountPublicId);
            query = query.Where(row => row.AccountId == accountId);
        }

        if (request.InstrumentId is not null)
        {
            var instrumentPublicId = Guid.Parse(request.InstrumentId);
            var instrumentId = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                                   .Where(row => row.TenantId == tenant.Id && row.PublicId == instrumentPublicId)
                                   .Select(row => (int?)row.Id)
                                   .SingleOrDefaultAsync(cancellationToken)
                               ?? throw new NotFoundException("Instrument", instrumentPublicId);
            query = query.Where(row => row.InstrumentId == instrumentId);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var records = await query.OrderByDescending(row => row.ReplayedAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedList<LedgerReplayDto>
        {
            Items = await LedgerReplayReader.ItemsAsync(db, tenant, records, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>R1: a SystemAdmin names the Tenant, a disabled one too. Tenant-admin-ledger-reads R9: any other caller
    /// reads the own Tenant.</summary>
    private async Task<Tenant> TenantAsync(GetLedgerReplaysQuery request, CancellationToken cancellationToken)
    {
        var tenants = db.Tenants.IgnoreQueryFilters().AsNoTracking();
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            return await tenants.SingleOrDefaultAsync(row => row.Id == currentUser.TenantId, cancellationToken)
                   ?? throw new NotFoundException("Tenant", "current");
        }

        var tenantPublicId = Guid.Parse(request.TenantId!);
        return await tenants.SingleOrDefaultAsync(row => row.PublicId == tenantPublicId, cancellationToken)
               ?? throw new NotFoundException("Tenant", tenantPublicId);
    }
}

/// <summary>Ledger-replay R38, R39: one record with its restated legs; a SystemAdmin reads any Tenant's, a TenantAdmin
/// the own Tenant's (tenant-admin-ledger-reads R10).</summary>
[Authorize(Policy = Policies.LedgerReplaysRead)]
public record GetLedgerReplayByIdQuery(Guid Id) : IRequest<LedgerReplayItemDto>;

public class GetLedgerReplayByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetLedgerReplayByIdQuery, LedgerReplayItemDto>
{
    public async Task<LedgerReplayItemDto> Handle(GetLedgerReplayByIdQuery request, CancellationToken cancellationToken)
    {
        // R38: a SystemAdmin reads the record of any Tenant by its id. Tenant-admin-ledger-reads R10: any other caller
        // reads a record of the own Tenant, and another Tenant's record is a 404, as a missing one is.
        var records = db.LedgerReplays.IgnoreQueryFilters().AsNoTracking().Where(row => row.PublicId == request.Id);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            records = records.Where(row => row.TenantId == currentUser.TenantId);
        }

        var record = await records.SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException("LedgerReplay", request.Id);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == record.TenantId, cancellationToken);
        var item = (await LedgerReplayReader.ItemsAsync(db, tenant, [record], cancellationToken)).Single();

        // R38: the legs in the order of the walk, bookedAt then the internal Transaction id.
        var legs = await (
                from leg in db.LedgerReplayLegs.IgnoreQueryFilters().AsNoTracking()
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                join security in db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                    on new { TransactionId = transaction.Id, record.AccountId, record.InstrumentId }
                    equals new { security.TransactionId, security.AccountId, security.InstrumentId }
                where leg.TenantId == record.TenantId && transaction.TenantId == record.TenantId && leg.LedgerReplayId == record.Id
                orderby transaction.BookedAt, transaction.Id
                select new { transaction.PublicId, transaction.BookedAt, transaction.Type, security.Quantity, leg.CostBefore, leg.CostAfter })
            .ToListAsync(cancellationToken);

        return new LedgerReplayItemDto(
            item.Id,
            item.TenantId,
            item.Account,
            item.Instrument,
            item.Cause,
            item.CauseTransactionId,
            item.ReplayedAt,
            item.RanBy,
            item.Quantity,
            item.CostCurrency,
            item.CostBefore,
            item.CostAfter,
            item.ProjectionBefore,
            item.RestatedLegs,
            legs.Select(leg => new LedgerReplayLegDto(
                    leg.PublicId, leg.BookedAt, leg.Type.ToString(), leg.Quantity, leg.CostBefore, leg.CostAfter))
                .ToList());
    }
}

internal static class LedgerReplayReader
{
    /// <summary>R37: the list items of the records of one Tenant, in the order given.</summary>
    public static async Task<IReadOnlyList<LedgerReplayDto>> ItemsAsync(
        IApplicationDbContext db, Tenant tenant, IReadOnlyList<LedgerReplay> records, CancellationToken cancellationToken)
    {
        var accountIds = records.Select(row => row.AccountId).Distinct().ToList();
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
        var instrumentIds = records.Select(row => row.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && instrumentIds.Contains(row.Id))
            .Select(row => new { row.Id, Ref = new LedgerCheckInstrumentRefDto(row.PublicId, row.Symbol, row.Name, row.QuoteCurrency.Trim()) })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);

        // A SystemAdmin has no Tenant, so the person is read without one.
        var personIds = records.Where(row => row.RanByUserId is not null).Select(row => row.RanByUserId!.Value).Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(row => personIds.Contains(row.Id))
            .Select(row => new { row.Id, Ref = new LedgerReplayPersonDto(row.PublicId, row.Name) })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);

        // Backdated entries R30: the entry or the Reversal that caused a record, by its PublicId.
        var causeIds = records.Where(row => row.CauseTransactionId is not null).Select(row => row.CauseTransactionId!.Value).Distinct().ToList();
        var causes = await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && causeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);

        return records
            .Select(row => new LedgerReplayDto(
                row.PublicId,
                tenant.PublicId,
                accounts[row.AccountId],
                instruments[row.InstrumentId],
                row.Cause.ToString(),
                row.CauseTransactionId is { } cause ? causes[cause] : null,
                row.ReplayedAt,
                row.RanByUserId is { } person ? people[person] : null,
                row.Quantity,
                row.CostCurrency.Trim(),
                row.CostBefore,
                row.CostAfter,
                row is { ProjectionQuantityBefore: { } quantity, ProjectionCostBefore: { } cost }
                    ? new LedgerReplayFigureDto(quantity, cost)
                    : null,
                row.RestatedLegs))
            .ToList();
    }
}
