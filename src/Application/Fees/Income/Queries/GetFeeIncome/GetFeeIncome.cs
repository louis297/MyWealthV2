using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Fees.Income.Queries.GetFeeIncome;

/// <summary>Fee-income-report R1, R3, R19: the fee income of the caller's scope over a period.</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetFeeIncomeQuery(Guid? TenantId = null, string? From = null, string? To = null) : IRequest<FeeIncomeDto>;

public class GetFeeIncomeQueryHandler : IRequestHandler<GetFeeIncomeQuery, FeeIncomeDto>
{
    public Task<FeeIncomeDto> Handle(GetFeeIncomeQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
