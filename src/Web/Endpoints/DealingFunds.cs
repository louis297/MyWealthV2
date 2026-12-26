using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The managed funds that can be dealt in (docs/features/fund-dealing.md R43).</summary>
public class DealingFunds : IEndpointGroup
{
    public static string RoutePrefix => "/dealing-funds";

    public static void Map(RouteGroupBuilder groupBuilder) =>
        groupBuilder.MapGet(GetDealingFunds).RequireAuthorization(Policies.DealingInstructionsRead);

    [EndpointSummary("List the funds that can be dealt in")]
    [EndpointDescription("Returns the open funds of the caller's tenant that have a unit, with the last price and the pricing day and the cut-off that an instruction entered now would get (R43).")]
    public static async Task<Ok<PagedList<DealingFundDto>>> GetDealingFunds(ISender sender, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingFundsQuery(page, pageSize, tenantId)));
}
