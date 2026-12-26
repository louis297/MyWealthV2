using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Applications and redemptions of units of a managed fund (docs/features/fund-dealing.md §8). No route deals an
/// instruction: the valuation run does.</summary>
public class DealingInstructions : IEndpointGroup
{
    public static string RoutePrefix => "/dealing-instructions";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetDealingInstructions).RequireAuthorization(Policies.DealingInstructionsRead);
        groupBuilder.MapGet(GetDealingInstruction, "{id:guid}").RequireAuthorization(Policies.DealingInstructionsRead);
        groupBuilder.MapPost(EnterDealingInstruction).RequireAuthorization(Policies.DealingInstructionsPlace);
        groupBuilder.MapPost(CancelDealingInstruction, "{id:guid}/cancel").RequireAuthorization(Policies.DealingInstructionsPlace);
    }

    [EndpointSummary("List dealing instructions")]
    [EndpointDescription("Returns the applications and redemptions of the accounts in the caller's scope, newest entered first (R41).")]
    public static async Task<Ok<PagedList<DealingInstructionDto>>> GetDealingInstructions(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? accountId = null,
        Guid? customerId = null,
        Guid? managedFundId = null,
        string? kind = null,
        string? status = null,
        string? pricingDay = null,
        string? from = null,
        string? to = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingInstructionsQuery(
            page, pageSize, accountId, customerId, managedFundId, kind, status, pricingDay, from, to, tenantId)));

    [EndpointSummary("Get a dealing instruction")]
    [EndpointDescription("Returns one application or redemption in the caller's scope. A Customer reads neither the memo, the persons nor the dealing settlement (R42).")]
    public static async Task<Ok<DealingInstructionDetailDto>> GetDealingInstruction(ISender sender, Guid id, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingInstructionByIdQuery(id, tenantId)));

    [EndpointSummary("Enter a dealing instruction")]
    [EndpointDescription("Enters an application or a redemption of units, which waits for the unit price of its pricing day and reserves its cash or its units. Requires Idempotency-Key (R6-R10).")]
    public static async Task<IResult> EnterDealingInstruction(ISender sender, HttpRequest httpRequest, EnterDealingInstructionCommand command)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key;
        command.RequestMethod = httpRequest.Method;
        command.RequestPath = httpRequest.Path.Value ?? RoutePrefix;
        var result = await sender.Send(command);
        if (result.StatusCode == StatusCodes.Status201Created)
        {
            using var body = JsonDocument.Parse(result.Body);
            httpRequest.HttpContext.Response.Headers.Location = $"{RoutePrefix}/{body.RootElement.GetProperty("id").GetGuid()}";
        }

        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Cancel a dealing instruction")]
    [EndpointDescription("Cancels an instruction that waits, before the cut-off of its pricing day, and releases what it reserved (R11).")]
    public static async Task<NoContent> CancelDealingInstruction(ISender sender, Guid id, CancelDealingInstructionCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
