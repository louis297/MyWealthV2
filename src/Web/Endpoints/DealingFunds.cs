using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Updates;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The managed funds that can be dealt in (docs/features/fund-dealing.md R43), and their released fund updates
/// (docs/features/fund-update.md R42, R43).</summary>
public class DealingFunds : IEndpointGroup
{
    public static string RoutePrefix => "/dealing-funds";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetDealingFunds).RequireAuthorization(Policies.DealingInstructionsRead);
        groupBuilder.MapGet(GetReleasedFundUpdates, "{managedFundId}/fund-updates").RequireAuthorization(Policies.DealingInstructionsRead);
        groupBuilder.MapGet(DownloadReleasedFundUpdate, "{managedFundId}/fund-updates/{quarterEnd}/download")
            .RequireAuthorization(Policies.DealingInstructionsRead);
    }

    [EndpointSummary("List the funds that can be dealt in")]
    [EndpointDescription("Returns the open funds of the caller's tenant that have a unit, with the last price and the pricing day and the cut-off that an instruction entered now would get (R43).")]
    public static async Task<Ok<PagedList<DealingFundDto>>> GetDealingFunds(ISender sender, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingFundsQuery(page, pageSize, tenantId)));

    [EndpointSummary("List the released fund updates of a fund")]
    [EndpointDescription("Returns the quarter ends whose fund update the firm released, the latest first, for a fund of the caller's tenant that has a unit, open or closed (fund-update R42).")]
    public static async Task<Ok<PagedList<ReleasedFundUpdateDto>>> GetReleasedFundUpdates(
        ISender sender, Guid managedFundId, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetReleasedFundUpdatesQuery(managedFundId, page, pageSize, tenantId)));

    [EndpointSummary("Download the released fund update of a quarter")]
    [EndpointDescription("Returns the PDF of the current release. 404 for a quarter end with none (fund-update R43).")]
    public static async Task<IResult> DownloadReleasedFundUpdate(ISender sender, Guid managedFundId, string quarterEnd, Guid? tenantId = null)
    {
        var pdf = await sender.Send(new DownloadReleasedFundUpdateQuery(managedFundId, quarterEnd, tenantId));
        return Results.File(pdf.Content, "application/pdf", pdf.FileName);
    }
}
