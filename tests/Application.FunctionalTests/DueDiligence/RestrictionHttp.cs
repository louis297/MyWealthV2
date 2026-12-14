using System.Net;
using MyWealthV2.Application.FunctionalTests.Infrastructure;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The restriction of a Customer (docs/features/due-diligence-decision.md §4.7), for the fixtures of the flows it
/// refuses.</summary>
internal static class RestrictionHttp
{
    public const string Reason = "The firm is looking at a deposit before it takes more money.";

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/restrictions";

    /// <summary>A TenantAdmin restricts the Customer; returns the id of the restriction.</summary>
    public static async Task<Guid> RestrictAsync(string tenantAdminToken, Guid customerId) =>
        await EvidenceHttp.CreatedIdAsync(await DueDiligenceHttp.Send(
            HttpMethod.Post, Path(customerId), tenantAdminToken, new { reason = Reason }));

    public static async Task LiftAsync(string tenantAdminToken, Guid customerId, Guid restrictionId)
    {
        var response = await DueDiligenceHttp.Send(
            HttpMethod.Post, $"{Path(customerId)}/{restrictionId}/lift", tenantAdminToken, new { note = "Looked at; no concern." });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    /// <summary>A 400 <c>customer_restricted</c> whose detail names the action and not the reason (R37).</summary>
    public static async Task ShouldBeRestrictedAsync(HttpResponseMessage response, string action)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        var problem = await ProblemResponse.ReadAsync(response);
        problem.Code.ShouldBe("customer_restricted");
        problem.Title.ShouldBe("Customer is restricted");
        problem.Detail.ShouldBe($"Cannot {action} while the customer is restricted. A firm administrator can lift the restriction.");
        content.ShouldNotContain(Reason);
    }
}
