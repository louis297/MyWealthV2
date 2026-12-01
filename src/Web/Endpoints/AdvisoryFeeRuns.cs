using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advisory fee runs under the <c>/fees</c> namespace prefix (advisory-fee-accrual §8). <c>{id}</c> takes a GUID
/// only.</summary>
public class AdvisoryFeeRuns : IEndpointGroup
{
    public static string RoutePrefix => "/fees/advisory-runs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdvisoryFeeRuns).RequireAuthorization(Policies.AdvisoryFeeRunsRead);
        groupBuilder.MapGet(GetAdvisoryFeeRun, "{id:guid}").RequireAuthorization(Policies.AdvisoryFeeRunsRead);
        groupBuilder.MapPost(StartAdvisoryFeeRun).RequireAuthorization(Policies.AdvisoryFeeRunsStart);
    }

    [EndpointSummary("List advisory fee runs")]
    [EndpointDescription("A Tenant's advisory fee runs, newest first, with their counts and the amounts accrued per currency. A SystemAdmin names the tenant.")]
    public static async Task<Ok<PagedList<AdvisoryFeeRunDto>>> GetAdvisoryFeeRuns(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? tenantId = null,
        string? trigger = null,
        string? from = null,
        string? to = null) =>
        TypedResults.Ok(await sender.Send(new GetAdvisoryFeeRunsQuery(page, pageSize, tenantId, trigger, from, to)));

    [EndpointSummary("Get an advisory fee run")]
    [EndpointDescription("One advisory fee run with its through date, trigger, counts and the amounts accrued per currency.")]
    public static async Task<Ok<AdvisoryFeeRunDto>> GetAdvisoryFeeRun(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetAdvisoryFeeRunByIdQuery(id)));

    [EndpointSummary("Start an advisory fee run")]
    [EndpointDescription("Accrues the advisory fee of every Open Custodial account of a Tenant at once, through a date no later than the last final day (today minus two days, UTC). Posts nothing.")]
    public static async Task<Created<CreatedAdvisoryFeeRunDto>> StartAdvisoryFeeRun(ISender sender, StartAdvisoryFeeRunCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/fees/advisory-runs/{id}", new CreatedAdvisoryFeeRunDto(id));
    }
}
