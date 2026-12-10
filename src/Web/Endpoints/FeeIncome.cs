using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.Fees.Income.Queries.GetFeeIncome;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Fee income under the <c>/fees</c> namespace prefix (fee-income-report §8; api-design §7.9).</summary>
public class FeeIncome : IEndpointGroup
{
    public static string RoutePrefix => "/fees/income";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetFeeIncome).RequireAuthorization(Policies.FeesRead);
    }

    [EndpointSummary("Get the fee income")]
    [EndpointDescription("Returns the fee income of the caller's scope from `from` to `to`, both required, at most 366 days and up to the last final day: the advisory fee accrued, billed, collected and waived, the unpaid fee at each end, and the trade fees, in the reporting currency, per currency, per Adviser and per Customer; the charges of the period by billing month; and the fees taken to date. Custodial accounts only.")]
    public static async Task<Ok<FeeIncomeDto>> GetFeeIncome(
        ISender sender,
        Guid? tenantId = null,
        string? from = null,
        string? to = null)
    {
        var result = await sender.Send(new GetFeeIncomeQuery(tenantId, from, to));
        return TypedResults.Ok(result);
    }
}
