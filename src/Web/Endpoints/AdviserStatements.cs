using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Disclosure;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-disclosure §8: what the firm states about an Adviser, a sub-resource of <c>/users/advisers/{id}</c>.</summary>
public class AdviserStatements : IEndpointGroup
{
    public static string RoutePrefix => "/users/advisers/{id:guid}/adviser-statement";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdviserStatement).RequireAuthorization(Policies.AdvisersManage);
        groupBuilder.MapGet(GetAdviserStatementVersion, "versions/{number:int}").RequireAuthorization(Policies.AdvisersManage);
        groupBuilder.MapPut(WriteAdviserStatement, string.Empty).RequireAuthorization(Policies.AdvisersManage);
    }

    [EndpointSummary("Get the adviser statement of an adviser")]
    [EndpointDescription("The current version of what the firm states about the person for its disclosure: whether they are a financial adviser who gives advice on behalf of the firm, and any reliability event, with the list of versions. An adviser for whom none was written reads version 0. TenantAdmin only.")]
    public static async Task<Ok<AdviserStatementDto>> GetAdviserStatement(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetAdviserStatementQuery(id)));

    [EndpointSummary("Get a version of the adviser statement of an adviser")]
    [EndpointDescription("One version by its number. A version never changes. A number that is not a version, 0 among them, is a 404. TenantAdmin only.")]
    public static async Task<Ok<AdviserStatementVersionDto>> GetAdviserStatementVersion(ISender sender, Guid id, int number) =>
        TypedResults.Ok(await sender.Send(new GetAdviserStatementVersionQuery(id, number)));

    [EndpointSummary("Write the adviser statement of an adviser")]
    [EndpointDescription("Makes what is sent a new version, the current one at once. replaces is the number of the current version as the caller read it, 0 while none was written; another number is a 409. material says whether this version changes the statement materially, as the person who writes it says. TenantAdmin only.")]
    public static async Task<NoContent> WriteAdviserStatement(ISender sender, Guid id, WriteAdviserStatementCommand command)
    {
        await sender.Send(command.For(id));
        return TypedResults.NoContent();
    }
}
