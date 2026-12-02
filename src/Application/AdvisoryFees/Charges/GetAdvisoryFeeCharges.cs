using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdvisoryFees.Charges;

/// <summary>Advisory-fee-collection R1, R27: the advisory fee charges of one Account, the latest <c>periodTo</c> first.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAdvisoryFeeChargesQuery(
    Guid AccountId,
    int Page = 1,
    int PageSize = 20,
    string? Unpaid = null,
    string? From = null,
    string? To = null,
    string? TenantId = null) : IRequest<PagedList<AdvisoryFeeChargeDto>>;

/// <summary>R27: <c>unpaid</c> is <c>true</c> or <c>false</c>; <c>from</c> and <c>to</c> are days on <c>periodTo</c>,
/// <c>from</c> not after <c>to</c>; at most 100 a page; no caller names a tenant (R1).</summary>
public class GetAdvisoryFeeChargesQueryValidator : AbstractValidator<GetAdvisoryFeeChargesQuery>
{
    public GetAdvisoryFeeChargesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Unpaid)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Unpaid must be true or false.");
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.TenantId).Must(tenantId => tenantId is null).WithMessage("TenantId cannot be set.");
    }
}

public class GetAdvisoryFeeChargesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdvisoryFeeChargesQuery, PagedList<AdvisoryFeeChargeDto>>
{
    public async Task<PagedList<AdvisoryFeeChargeDto>> Handle(GetAdvisoryFeeChargesQuery request, CancellationToken cancellationToken)
    {
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        var query = AdvisoryFeeChargeReader.Of(db, account);
        if (request.Unpaid is not null)
        {
            query = bool.Parse(request.Unpaid)
                ? query.Where(charge => charge.CollectedAmount + charge.WaivedAmount < charge.Amount)
                : query.Where(charge => charge.CollectedAmount + charge.WaivedAmount >= charge.Amount);
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(charge => charge.PeriodTo >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(charge => charge.PeriodTo <= to);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var charges = await query
            .OrderByDescending(charge => charge.PeriodTo)
            .ThenByDescending(charge => charge.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<AdvisoryFeeChargeDto>
        {
            Items = await AdvisoryFeeChargeReader.ItemsAsync(db, currentUser, account, charges, withCollections: false, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Advisory-fee-collection R1, R27: one advisory fee charge of an Account, with its collections.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAdvisoryFeeChargeByIdQuery(Guid AccountId, Guid Id, string? TenantId = null) : IRequest<AdvisoryFeeChargeDto>;

public class GetAdvisoryFeeChargeByIdQueryValidator : AbstractValidator<GetAdvisoryFeeChargeByIdQuery>
{
    public GetAdvisoryFeeChargeByIdQueryValidator()
    {
        RuleFor(query => query.TenantId).Must(tenantId => tenantId is null).WithMessage("TenantId cannot be set.");
    }
}

public class GetAdvisoryFeeChargeByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdvisoryFeeChargeByIdQuery, AdvisoryFeeChargeDto>
{
    public async Task<AdvisoryFeeChargeDto> Handle(GetAdvisoryFeeChargeByIdQuery request, CancellationToken cancellationToken)
    {
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        // R1: a charge that is not of the Account in the path is 404.
        var charge = await AdvisoryFeeChargeReader.Of(db, account)
                         .SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                     ?? throw new NotFoundException("AdvisoryFeeCharge", request.Id);
        return (await AdvisoryFeeChargeReader.ItemsAsync(db, currentUser, account, [charge], withCollections: true, cancellationToken))
            .Single();
    }
}

internal static class AdvisoryFeeChargeReader
{
    public static IQueryable<AdvisoryFeeCharge> Of(IApplicationDbContext db, Account account) =>
        db.AdvisoryFeeCharges.IgnoreQueryFilters().AsNoTracking()
            .Where(charge => charge.TenantId == account.TenantId && charge.AccountId == account.Id);

    /// <summary>R27: the items of <paramref name="charges"/>, with the run, the waiver's person and, for an item, the
    /// <c>Fee</c> Transactions that collected each. A Customer sees no note and no person of a waiver.</summary>
    public static async Task<IReadOnlyList<AdvisoryFeeChargeDto>> ItemsAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Account account,
        IReadOnlyList<AdvisoryFeeCharge> charges,
        bool withCollections,
        CancellationToken cancellationToken)
    {
        var runIds = charges.Select(charge => charge.AdvisoryFeeRunId).Distinct().ToList();
        var runs = await db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToDictionaryAsync(run => run.Id, run => run.PublicId, cancellationToken);
        var personIds = charges.Select(charge => charge.WaivedByUserId).OfType<int>().Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new AdvisoryFeeChargePersonDto(user.PublicId, user.Name), cancellationToken);
        var chargeIds = charges.Select(charge => (int?)charge.Id).ToList();
        var collections = withCollections
            ? (await (
                    from detail in db.TransactionFeeDetails.IgnoreQueryFilters().AsNoTracking()
                    join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on detail.TransactionId equals transaction.Id
                    where chargeIds.Contains(detail.AdvisoryFeeChargeId) && transaction.TenantId == account.TenantId
                    orderby transaction.Id
                    select new
                    {
                        ChargeId = detail.AdvisoryFeeChargeId!.Value,
                        Item = new AdvisoryFeeCollectionDto(transaction.PublicId, detail.FeeAmount, transaction.BookedAt)
                    })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.ChargeId, row => row.Item)
            : null;
        var customer = currentUser.Role == UserRole.Customer;

        return charges.Select(charge => new AdvisoryFeeChargeDto
        {
            Id = charge.PublicId,
            AccountId = account.PublicId,
            Currency = charge.Currency.Trim(),
            PeriodFrom = charge.PeriodFrom,
            PeriodTo = charge.PeriodTo,
            Days = charge.Days,
            AverageValue = charge.AverageValue,
            AccruedAmount = charge.AccruedAmount,
            Amount = charge.Amount,
            CollectedAmount = charge.CollectedAmount,
            WaivedAmount = charge.WaivedAmount,
            UnpaidAmount = charge.Unpaid,
            ChargedAt = charge.ChargedAt,
            RunId = runs[charge.AdvisoryFeeRunId],
            Collections = collections?[charge.Id].ToList(),
            Waiver = charge.WaivedAt is { } waivedAt
                ? new AdvisoryFeeWaiverDto(
                    charge.WaivedAmount,
                    customer ? null : charge.WaiveNote,
                    customer || charge.WaivedByUserId is not { } by ? null : people.GetValueOrDefault(by),
                    waivedAt)
                : null,
            RowVersion = Convert.ToBase64String(charge.RowVersion ?? [])
        }).ToList();
    }
}

/// <summary>R27: one advisory fee charge. A list item has no <c>collections</c>.</summary>
public sealed record AdvisoryFeeChargeDto
{
    public required Guid Id { get; init; }

    public required Guid AccountId { get; init; }

    public required string Currency { get; init; }

    public required DateOnly PeriodFrom { get; init; }

    public required DateOnly PeriodTo { get; init; }

    public required int Days { get; init; }

    public required decimal AverageValue { get; init; }

    public required decimal AccruedAmount { get; init; }

    public required decimal Amount { get; init; }

    public required decimal CollectedAmount { get; init; }

    public required decimal WaivedAmount { get; init; }

    public required decimal UnpaidAmount { get; init; }

    public required DateTimeOffset ChargedAt { get; init; }

    public required Guid RunId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AdvisoryFeeCollectionDto>? Collections { get; init; }

    public AdvisoryFeeWaiverDto? Waiver { get; init; }

    public required string RowVersion { get; init; }
}

/// <summary>R27: a <c>Fee</c> Transaction that collected part of a charge.</summary>
public sealed record AdvisoryFeeCollectionDto(Guid TransactionId, decimal Amount, DateTimeOffset BookedAt);

/// <summary>R22, R27: the waiver of a charge; <c>note</c> and <c>waivedBy</c> are null for a Customer.</summary>
public sealed record AdvisoryFeeWaiverDto(decimal Amount, string? Note, AdvisoryFeeChargePersonDto? WaivedBy, DateTimeOffset WaivedAt);

public sealed record AdvisoryFeeChargePersonDto(Guid Id, string Name);
