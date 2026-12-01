using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.AdvisorySchedules;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R1, R27, R30: the advisory fee rates that apply to one Account.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountAdvisoryFeeScheduleQuery(Guid AccountId) : IRequest<AccountAdvisoryFeeScheduleDto>;

public class GetAccountAdvisoryFeeScheduleQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetAccountAdvisoryFeeScheduleQuery, AccountAdvisoryFeeScheduleDto>
{
    public async Task<AccountAdvisoryFeeScheduleDto> Handle(
        GetAccountAdvisoryFeeScheduleQuery request, CancellationToken cancellationToken)
    {
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        if (account.CustodyMode != CustodyMode.Custodial)
        {
            // R27: an External account pays no advisory fee.
            return new AccountAdvisoryFeeScheduleDto(account.Currency, null, []);
        }

        var today = AdvisoryFeeScheduleRules.Today(time);
        var schedules = await db.AdvisoryFeeSchedules.IgnoreQueryFilters().AsNoTracking()
            .Include(schedule => schedule.BandRows)
            .Where(schedule => schedule.TenantId == account.TenantId && schedule.Currency == account.Currency)
            .OrderBy(schedule => schedule.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var current = schedules.LastOrDefault(schedule => schedule.IsInEffect(today));
        return new AccountAdvisoryFeeScheduleDto(
            account.Currency,
            current is null ? null : Rates(current),
            schedules.Where(schedule => !schedule.IsInEffect(today)).Select(Rates).ToList());
    }

    private static AccountAdvisoryFeeRatesDto Rates(AdvisoryFeeSchedule schedule) =>
        new(schedule.PublicId, schedule.EffectiveFrom, schedule.Bands.Select(band => new FeeBandDto(band.From, band.RatePercent)).ToList());
}

/// <summary>R27: the Account's currency, the schedule that applies today, and the pending rows by first day.</summary>
public sealed record AccountAdvisoryFeeScheduleDto(
    string Currency,
    AccountAdvisoryFeeRatesDto? Current,
    IReadOnlyList<AccountAdvisoryFeeRatesDto> Upcoming);

/// <summary>R27: a schedule row as an Account reads it, with no row version and no in-effect flag.</summary>
public sealed record AccountAdvisoryFeeRatesDto(Guid Id, DateOnly EffectiveFrom, IReadOnlyList<FeeBandDto> Bands);
