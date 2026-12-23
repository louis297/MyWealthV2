using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R1, R8, R37 to R39: the reads of the review of one Customer.</summary>
[Parallelizable]
public class AdviceReviewReadsTests : TestBase
{
    [Test]
    public async Task ACustomerWithNothing_IsNotDue_AndTheListsAreEmpty()
    {
        var world = await NominatedWorld.CreateAsync();

        var review = await ReviewAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        AdviceHttp.Names(review).ShouldBe(["due", "dueSince", "checkedAt", "lastDecisionAt", "reasons", "records", "riskProfile"]);
        review.GetProperty("due").GetBoolean().ShouldBeFalse();
        foreach (var none in new[] { "dueSince", "checkedAt", "lastDecisionAt", "riskProfile" })
        {
            review.GetProperty(none).ValueKind.ShouldBe(JsonValueKind.Null, none);
        }

        review.GetProperty("reasons").GetArrayLength().ShouldBe(0);
        review.GetProperty("records").GetArrayLength().ShouldBe(0);
        (await ReasonsAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACustomerWithOpenReasons_IsDueSinceTheOldest_AndTheListIsNewestFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        Guid[] raised = [await RaiseAsync(token, customer), await RaiseAsync(token, customer), await RaiseAsync(token, customer)];
        await RaiseAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        var review = await ReviewAsync(token, customer);

        review.GetProperty("due").GetBoolean().ShouldBeTrue();
        var reasons = review.GetProperty("reasons").EnumerateArray().ToArray();
        IdsOf(reasons).ShouldBe(raised);
        review.GetProperty("dueSince").GetRawText().ShouldBe(reasons[0].GetProperty("raisedAt").GetRawText());
        IdsOf(await ReasonsAsync(token, customer)).ShouldBe(raised.Reverse());
        IdsOf(await ReasonsAsync(token, customer, "status=Open")).ShouldBe(raised.Reverse());
        IdsOf(await ReasonsAsync(token, customer, "page=2&pageSize=2")).ShouldBe([raised[0]]);
        (await ReasonsAsync(token, customer, "status=Closed")).ShouldBeEmpty();
        foreach (var wrong in new[] { "status=open", "status=Open,Closed", "status=0", "page=0", "pageSize=0", "pageSize=101" })
        {
            await AdviceHttp.Send(HttpMethod.Get, $"{ReasonsPath(customer)}?{wrong}", token)
                .ShouldBeAsync(HttpStatusCode.BadRequest, wrong);
        }

        await AdviceHttp.ShouldBeRefusedAsync(
            await AdviceHttp.Send(HttpMethod.Get, $"{ReasonsPath(customer)}?status=Due", token), "Status", "Status must be Open or Closed.");
    }

    [Test]
    public async Task EachCaller_ReadsTheCustomersOfTheirScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var customer = world.OtherCustomer.PublicId;
        await RaiseAsync(world.TenantAdmin.AccessToken, customer);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var path in Reads(customer))
        {
            foreach (var token in new[] { world.TenantAdmin.AccessToken, officer })
            {
                (await GetAsync(token, path)).GetRawText().ShouldContain(path == DecisionsPath(customer) ? "items" : Note, customMessage: path);
            }

            await AdviceHttp.Send(HttpMethod.Get, path, null).ShouldBeAsync(HttpStatusCode.Unauthorized, path);
            foreach (var token in new[] { system, world.OtherCustomerToken.AccessToken })
            {
                await AdviceHttp.Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.Forbidden, path);
            }

            foreach (var token in new[] { world.AdviserToken.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
            {
                await AdviceHttp.Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.NotFound, path);
            }
        }

        foreach (var path in Reads(Guid.NewGuid()).Concat(Reads(world.Adviser.PublicId)))
        {
            await AdviceHttp.Send(HttpMethod.Get, path, world.TenantAdmin.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound, path);
        }
    }

    private static string[] Reads(Guid customerId) => [Path(customerId), ReasonsPath(customerId), DecisionsPath(customerId)];
}
