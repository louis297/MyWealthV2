using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Disclosure;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.Commands.ChangeCurrentUserPassword;
using MyWealthV2.Application.Users.Commands.UpdateCurrentUser;
using MyWealthV2.Application.Users.Queries.GetCurrentUser;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

public class Users : IEndpointGroup
{
    public static string RoutePrefix => "/users";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetMe, "me").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapPut(UpdateMe, "me").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapPut(ChangePassword, "me/password").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyTaxProfile, "me/tax-profile").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyDueDiligence, "me/due-diligence").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyFactFind, "me/fact-find").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyFactFindVersion, "me/fact-find/versions/{number:int}").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyAdviceRecords, "me/advice-records").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyAdviceRecord, "me/advice-records/{adviceRecordId:guid}").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyAdviceDocument, "me/advice-records/{adviceRecordId:guid}/document").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyRiskProfile, "me/risk-profile").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyRiskProfileAssessment, "me/risk-profile/assessments/{assessmentId:guid}")
            .RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyAdviserStatement, "me/adviser-statement").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyDisclosures, "me/disclosures").RequireAuthorization(Policies.UsersMe);
        groupBuilder.MapGet(GetMyDisclosureLine, "me/disclosures/{disclosureId:guid}").RequireAuthorization(Policies.UsersMe);
    }

    [EndpointSummary("List my disclosures")]
    [EndpointDescription("What the signed-in Customer was given of the firm's disclosure, the latest day first. Not a withdrawn line, and no state. Any other role gets 404.")]
    public static async Task<Ok<MyDisclosuresDto>> GetMyDisclosures(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyDisclosuresQuery()));

    [EndpointSummary("Get one of my disclosures")]
    [EndpointDescription("What the signed-in Customer was given on one day, in the words of the version they were given, with the advisory fee schedules of that day. Not the firm's notes and not who recorded it. A withdrawn line, another customer's and an unknown one are a 404.")]
    public static async Task<Ok<MyDisclosureDto>> GetMyDisclosureLine(ISender sender, Guid disclosureId) =>
        TypedResults.Ok(await sender.Send(new GetMyDisclosureLineQuery(disclosureId)));

    [EndpointSummary("Get my adviser statement")]
    [EndpointDescription("What the firm states about the signed-in Adviser for its disclosure, with the list of versions. Not who wrote it. Any other role gets 404.")]
    public static async Task<Ok<MyAdviserStatementDto>> GetMyAdviserStatement(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyAdviserStatementQuery()));

    [EndpointSummary("Get my risk profile")]
    [EndpointDescription("The signed-in Customer's current risk profile assessment and one line for each assessment in force. Not who recorded them, and not a withdrawn one. Any other role gets 404.")]
    public static async Task<Ok<MyRiskProfileDto>> GetMyRiskProfile(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyRiskProfileQuery()));

    [EndpointSummary("Get one of my risk profile assessments")]
    [EndpointDescription("One assessment of the signed-in Customer: each question, the answer chosen, the score, the profile and the reason. A withdrawn one is a 404. Any other role gets 404.")]
    public static async Task<Ok<MyRiskProfileAssessmentDto>> GetMyRiskProfileAssessment(ISender sender, Guid assessmentId) =>
        TypedResults.Ok(await sender.Send(new GetMyRiskProfileAssessmentQuery(assessmentId)));

    [EndpointSummary("Get my fact find")]
    [EndpointDescription("What the firm wrote down about the signed-in Customer for its advice, as the Customer said it. Not who wrote it or the row version. Any other role gets 404.")]
    public static async Task<Ok<MyFactFindDto>> GetMyFactFind(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyFactFindQuery()));

    [EndpointSummary("Get a version of my fact find")]
    [EndpointDescription("One version of the signed-in Customer's fact find by its number, which given advice may rest on. Not who wrote it. A number that is not a version is a 404. Any other role gets 404.")]
    public static async Task<Ok<MyFactFindVersionDto>> GetMyFactFindVersion(ISender sender, int number) =>
        TypedResults.Ok(await sender.Send(new GetMyFactFindVersionQuery(number)));

    [EndpointSummary("List the advice I was given")]
    [EndpointDescription("The given advice records of the signed-in Customer, the one given last at the top, all on one page. Not a record in preparation and not a withdrawn one. Any other role gets 404.")]
    public static async Task<Ok<PagedList<MyAdviceRecordLineDto>>> GetMyAdviceRecords(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyAdviceRecordsQuery()));

    [EndpointSummary("Get advice I was given")]
    [EndpointDescription("One given advice record of the signed-in Customer as it was given, with each portfolio as it was recommended. Not the firm's notes about its own conduct, and no id of a person. A record in preparation or withdrawn is a 404. Any other role gets 404.")]
    public static async Task<Ok<MyAdviceRecordDto>> GetMyAdviceRecord(ISender sender, Guid adviceRecordId) =>
        TypedResults.Ok(await sender.Send(new GetMyAdviceRecordQuery(adviceRecordId)));

    [EndpointSummary("Download advice I was given")]
    [EndpointDescription("The PDF made for one given advice record of the signed-in Customer. A record that the Customer does not read, in preparation, withdrawn or another customer's, and one whose document is not made are a 404. Any other role gets 404.")]
    public static async Task<IResult> GetMyAdviceDocument(ISender sender, Guid adviceRecordId)
    {
        var file = await sender.Send(new GetMyAdviceDocumentQuery(adviceRecordId));
        return Results.File(file.Content, "application/pdf", file.FileName);
    }

    [EndpointSummary("Get my due diligence particulars")]
    [EndpointDescription("The signed-in Customer's own particulars as the firm holds them, and what is still missing. Not the relationship, who wrote it or the row version. Any other role gets 404.")]
    public static async Task<Ok<MyDueDiligenceDto>> GetMyDueDiligence(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyDueDiligenceQuery()));

    [EndpointSummary("Get my tax profile")]
    [EndpointDescription("The signed-in Customer's own tax profile, without who last changed it. Any other role gets 404.")]
    public static async Task<Ok<TaxProfileDto>> GetMyTaxProfile(ISender sender) =>
        TypedResults.Ok(await sender.Send(new GetMyTaxProfileQuery()));

    [EndpointSummary("Get the current user")]
    [EndpointDescription("Returns the authenticated person's profile. Does not issue tokens.")]
    public static async Task<Ok<CurrentUserDto>> GetMe(ISender sender)
    {
        var profile = await sender.Send(new GetCurrentUserQuery());
        return TypedResults.Ok(profile);
    }

    [EndpointSummary("Update the current user")]
    [EndpointDescription("Updates the authenticated person's display name only.")]
    public static async Task<NoContent> UpdateMe(ISender sender, UpdateCurrentUserCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Change the current user password")]
    [EndpointDescription("Changes the password after verifying the current one. Does not return tokens.")]
    public static async Task<NoContent> ChangePassword(ISender sender, ChangeCurrentUserPasswordCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
