using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R1, R26, R30 and advisory-fee-collection R28: the advisory fee accrual rows of one
/// Account, newest day first, each with the charge that billed it.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAdvisoryFeeAccrualsQuery(
    Guid AccountId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    bool? Complete = null,
    string? Billed = null,
    Guid? ChargeId = null) : IRequest<PagedList<AdvisoryFeeAccrualDto>>;

/// <summary>R26: <c>from</c> and <c>to</c> are <c>yyyy-MM-dd</c> days, <c>from</c> not after <c>to</c>; at most 100 a page.</summary>
public class GetAdvisoryFeeAccrualsQueryValidator : AbstractValidator<GetAdvisoryFeeAccrualsQuery>
{
    public GetAdvisoryFeeAccrualsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.Billed)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Billed must be true or false.");
    }
}

public class GetAdvisoryFeeAccrualsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdvisoryFeeAccrualsQuery, PagedList<AdvisoryFeeAccrualDto>>
{
    public async Task<PagedList<AdvisoryFeeAccrualDto>> Handle(
        GetAdvisoryFeeAccrualsQuery request, CancellationToken cancellationToken)
    {
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        var query = db.AdvisoryFeeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.AccountId == account.Id && row.TenantId == account.TenantId);
        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.Date <= to);
        }

        if (request.Complete is { } complete)
        {
            query = query.Where(row => row.Complete == complete);
        }

        // Advisory-fee-collection R28: the rows billed or not, and the rows of one charge of this Account.
        if (request.Billed is not null)
        {
            query = bool.Parse(request.Billed)
                ? query.Where(row => row.AdvisoryFeeChargeId != null)
                : query.Where(row => row.AdvisoryFeeChargeId == null);
        }

        if (request.ChargeId is { } chargePublicId)
        {
            query = query.Where(row => db.AdvisoryFeeCharges.IgnoreQueryFilters()
                .Any(charge => charge.Id == row.AdvisoryFeeChargeId && charge.PublicId == chargePublicId));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await (
                from row in query
                join schedule in db.AdvisoryFeeSchedules.IgnoreQueryFilters() on row.AdvisoryFeeScheduleId equals schedule.Id
                join charge in db.AdvisoryFeeCharges.IgnoreQueryFilters() on row.AdvisoryFeeChargeId equals charge.Id into charges
                from charge in charges.DefaultIfEmpty()
                orderby row.Date descending
                select new AdvisoryFeeAccrualDto(
                    row.Date, row.Value, row.Complete, row.EffectiveRatePercent, schedule.PublicId, row.Amount,
                    charge == null ? null : charge.PublicId, false))
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        // Advisory-fee-at-closure R13, R16: a row may still be billed while it has no charge and is after the latest
        // completed closure, as accruedAdvisoryFee reads it (advisory-fee-collection R6, R26).
        var closures = await ValuationDays.LastClosuresAsync(db, account.TenantId, [account.Id], cancellationToken);
        var closedOn = closures.GetValueOrDefault(account.Id) is { } completedAt ? LedgerDay.Of(completedAt) : (DateOnly?)null;
        items = items
            .Select(item => item with { Billable = item.ChargeId is null && (closedOn is null || item.Date > closedOn) })
            .ToList();
        return new PagedList<AdvisoryFeeAccrualDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>R26: one accrual row; advisory-fee-collection R28 adds its charge and advisory-fee-at-closure R16 whether
/// it may still be billed.</summary>
public sealed record AdvisoryFeeAccrualDto(
    DateOnly Date, decimal Value, bool Complete, decimal RatePercent, Guid ScheduleId, decimal Amount, Guid? ChargeId,
    bool Billable);
