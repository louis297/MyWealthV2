using System.Text.Json;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Applications and redemptions of units of a managed fund (docs/features/fund-dealing.md §8). No route deals an
/// instruction: the valuation run does.</summary>
public class DealingInstructions : IEndpointGroup
{
    public static string RoutePrefix => "/dealing-instructions";

    public static void Map(RouteGroupBuilder groupBuilder) =>
        groupBuilder.MapPost(EnterDealingInstruction).RequireAuthorization(Policies.DealingInstructionsPlace);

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
}
