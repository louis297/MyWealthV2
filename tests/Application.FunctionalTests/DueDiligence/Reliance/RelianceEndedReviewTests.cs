using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.VerificationByRelianceTests;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R21: the review reason RelianceEnded, raised by the review check where the
/// arrangement of a verification the approval rests on has ended and its records never came.</summary>
[Parallelizable]
public class RelianceEndedReviewTests : TestBase
{
    /// <summary>Ned's record, verified by reliance on Kauri, submitted by Ann and approved by Tess.</summary>
    private static async Task<(NominatedWorld World, Guid Party, Guid Arrangement, Guid Verification)> ApprovedOnRelianceAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await RecordedWorldAsync(name, code);
        var arrangement = await RelianceFixture.ArrangementAsync(world.TenantAdmin.AccessToken);
        var verification = await AddVerificationAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, party, ByReliance(arrangement));
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        return (world, party, arrangement, verification);
    }

    private static async Task EndAsync(string token, Guid arrangement)
    {
        var rowVersion = (await RelianceFixture.GetAsync(token, arrangement)).GetProperty("rowVersion").GetString();
        var response = await DueDiligenceHttp.Send(HttpMethod.Post, RelianceFixture.EndPath(arrangement), token,
            new { endedOn = "2026-09-30", note = "Kauri Wealth Limited was removed from the register.", rowVersion });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AfterAnEnd_TheCheckRaisesOneReason_WithItsDetail_ReadByTheAdviser_AndNoneASecondTime()
    {
        var (world, _, arrangement, verification) = await ApprovedOnRelianceAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ReviewHttp.CheckAsync(admin, customer);
        (await ReviewHttp.KindsAsync(admin, customer)).ShouldNotContain("RelianceEnded");

        await EndAsync(admin, arrangement);
        await ReviewHttp.CheckAsync(admin, customer);
        await ReviewHttp.CheckAsync(admin, customer);

        var reason = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer))
            .Where(row => row.GetProperty("kind").GetString() == "RelianceEnded").ShouldHaveSingleItem();
        reason.GetProperty("kind").GetString().ShouldBe("RelianceEnded");
        reason.GetProperty("detail").GetProperty("verification").GetGuid().ShouldBe(verification);
        reason.GetProperty("detail").GetProperty("arrangement").GetGuid().ShouldBe(arrangement);
        var stored = (await ReviewHttp.StoredAsync(customer)).Where(row => row.Kind == ReviewReasonKind.RelianceEnded).ToList();
        stored.ShouldHaveSingleItem();
        (await DueDiligenceHttp.GetAsync(admin, customer)).GetProperty("review").GetProperty("due").GetBoolean().ShouldBeTrue();
        var firm = await ReviewHttp.GetJsonAsync(admin, "/review-reasons?kind=RelianceEnded");
        firm.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid())
            .ShouldBe([reason.GetProperty("id").GetGuid()]);
    }

    [Test]
    public async Task ARecordWhoseRecordsWereReceived_RaisesNone()
    {
        var (world, party, arrangement, verification) = await ApprovedOnRelianceAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var passport = await AddDocumentAsync(token, customer, party);
        await VerificationRecordsTests.ReceiveAsync(token, customer, verification, [passport]);

        await EndAsync(world.TenantAdmin.AccessToken, arrangement);
        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, customer);

        (await ReviewHttp.KindsAsync(world.TenantAdmin.AccessToken, customer)).ShouldNotContain("RelianceEnded");
    }

    [Test]
    public async Task ARecordWithRecordsRequestedButNotReceived_RaisesOne()
    {
        var (world, _, arrangement, verification) = await ApprovedOnRelianceAsync();
        var customer = world.Customer.PublicId;
        await VerificationRecordsTests.RequestAsync(world.AdviserToken.AccessToken, customer, verification);

        await EndAsync(world.TenantAdmin.AccessToken, arrangement);
        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, customer);

        (await ReviewHttp.KindsAsync(world.TenantAdmin.AccessToken, customer)).ShouldContain("RelianceEnded");
    }

    [Test]
    public async Task ARecordThatWasNeverApproved_RaisesNone()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var arrangement = await RelianceFixture.ArrangementAsync(admin);
        await AddVerificationAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party, ByReliance(arrangement));
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await EndAsync(admin, arrangement);

        (await ReviewDb.CheckAtAsync(world.Customer.PublicId, ReviewHttp.Now)).ShouldBeEmpty();
        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ANoUpdateDecision_ClosesIt_AndNothingIsStopped()
    {
        var (world, _, arrangement, _) = await ApprovedOnRelianceAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await EndAsync(admin, arrangement);
        await ReviewHttp.CheckAsync(admin, customer);
        var reason = (await ReviewHttp.ReasonsAsync(admin, customer))
            .Single(row => row.GetProperty("kind").GetString() == "RelianceEnded").GetProperty("id").GetGuid();

        await ClientMoneyHttp.EnsureActiveForCustomerAsync(customer, "NZD");
        var account = await AccountHttp.Send(HttpMethod.Post, "/accounts", world.AdviserToken.AccessToken, new
        {
            customerId = customer, name = "Managed", type = "Brokerage", custodyMode = "Custodial", currency = "NZD"
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        var decision = await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), admin,
            new { reasons = new[] { reason }, note = "The customer's identity was checked again at the meeting of October." });
        decision.StatusCode.ShouldBe(HttpStatusCode.Created, await decision.Content.ReadAsStringAsync());

        var closed = (await ReviewHttp.ReasonsAsync(admin, customer))
            .Single(row => row.GetProperty("kind").GetString() == "RelianceEnded");
        closed.GetProperty("status").GetString().ShouldBe("Closed");
    }
}
