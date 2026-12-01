using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R1, R27, R30: the advisory fee rates that apply to one Account.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountAdvisoryFeeScheduleQuery(Guid AccountId) : IRequest<AccountAdvisoryFeeScheduleDto>;

public class GetAccountAdvisoryFeeScheduleQueryHandler : IRequestHandler<GetAccountAdvisoryFeeScheduleQuery, AccountAdvisoryFeeScheduleDto>
{
    public Task<AccountAdvisoryFeeScheduleDto> Handle(GetAccountAdvisoryFeeScheduleQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>R27: the Account's currency, the schedule that applies today, and the pending rows by first day.</summary>
public sealed record AccountAdvisoryFeeScheduleDto(
    string Currency,
    AccountAdvisoryFeeRatesDto? Current,
    IReadOnlyList<AccountAdvisoryFeeRatesDto> Upcoming);

/// <summary>R27: a schedule row as an Account reads it, with no row version and no in-effect flag.</summary>
public sealed record AccountAdvisoryFeeRatesDto(Guid Id, DateOnly EffectiveFrom, IReadOnlyList<FeeBandDto> Bands);
