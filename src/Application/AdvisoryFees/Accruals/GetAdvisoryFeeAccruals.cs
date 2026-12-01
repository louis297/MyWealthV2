using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R1, R26, R30: the advisory fee accrual rows of one Account, newest day first.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAdvisoryFeeAccrualsQuery(
    Guid AccountId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    bool? Complete = null) : IRequest<PagedList<AdvisoryFeeAccrualDto>>;

public class GetAdvisoryFeeAccrualsQueryHandler : IRequestHandler<GetAdvisoryFeeAccrualsQuery, PagedList<AdvisoryFeeAccrualDto>>
{
    public Task<PagedList<AdvisoryFeeAccrualDto>> Handle(GetAdvisoryFeeAccrualsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>R26: one accrual row.</summary>
public sealed record AdvisoryFeeAccrualDto(DateOnly Date, decimal Value, bool Complete, decimal RatePercent, Guid ScheduleId, decimal Amount);
