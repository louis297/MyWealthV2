using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R36: the gate reads "approved" and not the kind of holder.</summary>
[Parallelizable]
public class EntityGateTests : TestBase
{
    private static async Task<HttpResponseMessage> OpenAsync(string accessToken, Guid customerId)
    {
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(customerId, "NZD");
        return await AccountHttp.Send(HttpMethod.Post, "/accounts", accessToken,
            new { customerId, name = "Managed", type = "Brokerage", custodyMode = "Custodial", currency = "NZD" });
    }

    [Test]
    public async Task ACustodialAccount_OpensForAnApprovedTrust()
    {
        var (world, _) = await EntityHttp.ApprovedTrustAsync();

        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task ACustodialAccount_OpensForAnApprovedCompany()
    {
        var world = await EntityHttp.ApprovedCompanyAsync();

        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task ACustodialAccount_DoesNotOpenForATrustInPreparation()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, EntityHttp.TrustBody(EntityHttp.Robin()));

        var response = await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("due_diligence_not_approved");
    }
}
