using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Interest.TaxProfiles;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Interest-run §8: the Customer tax profile, a sub-resource of <c>/users/customers/{customerId}</c>, with its investor rate
/// notices (docs/features/fund-tax.md §8) and the IRD number (docs/features/fund-tax-statements.md §8).</summary>
public class TaxProfiles : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerTaxProfile, "{customerId:guid}/tax-profile").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPut(SetCustomerTaxProfile, "{customerId:guid}/tax-profile").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPut(StoreCustomerIrdNumber, "{customerId:guid}/tax-profile/ird-number").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapDelete(RemoveCustomerIrdNumber, "{customerId:guid}/tax-profile/ird-number").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetInvestorRateNotices, "{customerId:guid}/tax-profile/investor-rate-notices").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RecordInvestorRateNotice, "{customerId:guid}/tax-profile/investor-rate-notices").RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("Get a customer's tax profile")]
    [EndpointDescription("Tax residency, IRD number held and the chosen RWT rate, with the withholding they give, and the rate for the income of a managed fund: the latest notice, the rates a notice may have, and what a quarter that ended today would use. A Customer with nothing saved reads as not provided.")]
    public static async Task<Ok<TaxProfileDto>> GetCustomerTaxProfile(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerTaxProfileQuery(customerId)));

    [EndpointSummary("Set a customer's tax profile")]
    [EndpointDescription("Replaces the three attributes. rowVersion is the one the read returned, null for the first write.")]
    public static async Task<NoContent> SetCustomerTaxProfile(ISender sender, Guid customerId, SetCustomerTaxProfileCommand command)
    {
        command.Path = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Store a customer's IRD number")]
    [EndpointDescription("Stores the number, 8 or 9 digits that pass the check digit, while the tax profile says that it is held. Every read gives it masked. No rowVersion: the last write holds (fund-tax-statements R5).")]
    public static async Task<NoContent> StoreCustomerIrdNumber(ISender sender, Guid customerId, StoreCustomerIrdNumberCommand command)
    {
        command.Path = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Remove a customer's IRD number")]
    [EndpointDescription("Takes the stored number away. 204 also when none is stored (fund-tax-statements R5).")]
    public static async Task<NoContent> RemoveCustomerIrdNumber(ISender sender, Guid customerId)
    {
        await sender.Send(new RemoveCustomerIrdNumberCommand(customerId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List a customer's investor rate notices")]
    [EndpointDescription("Returns a paged list of the rates the Customer told the firm for the income of a multi-rate PIE, the latest day first (fund-tax R37).")]
    public static async Task<Ok<PagedList<InvestorRateNoticeDto>>> GetInvestorRateNotices(
        ISender sender, Guid customerId, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetInvestorRateNoticesQuery(customerId, page, pageSize)));

    [EndpointSummary("Record an investor rate notice")]
    [EndpointDescription("Records the rate a Customer told the firm, with the day they told it. A notice is never changed: a new one is recorded. The tax profile and its rowVersion do not move (fund-tax R5).")]
    public static async Task<Created<CreatedInvestorRateNoticeDto>> RecordInvestorRateNotice(
        ISender sender, Guid customerId, RecordInvestorRateNoticeCommand command)
    {
        command.Path = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"/users/customers/{customerId}/tax-profile/investor-rate-notices", new CreatedInvestorRateNoticeDto(id));
    }
}
