using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R29 to R33, R38 to R40: a person states that they looked at the advice again and gave none.</summary>
[Parallelizable]
public class NoNewAdviceDecisionTests : TestBase
{
    private const string DecisionNote = "The goal and the time to it are as before.";
    private const string ReasonsMessage = "Reasons must name open advice review reasons of this customer.";

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> PostAsync(string? token, Guid customer, object body) =>
        AdviceHttp.Send(HttpMethod.Post, DecisionsPath(customer), token, body);

    private static async Task<Guid> DecideAsync(string token, Guid customer, params Guid[] reasons) =>
        await CreatedAsync(await PostAsync(token, customer, new { reasons, note = DecisionNote }));

    /// <summary>A record of Ned given on <paramref name="givenOn"/>, for a portfolio of the firm.</summary>
    private static Task<(Guid Record, Guid Recommendation)> GivenAsync(NominatedWorld world, Guid portfolio, DateOnly givenOn, string? outcome = null) =>
        AssignmentAdviceHttp.GivenAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, "Assign", null, portfolio, outcome, givenOn: Day(givenOn));

    [Test]
    public async Task ADecision_ClosesTheReasonsItNames_OfAnyKind_AndNoOther()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.AssignedWithoutAdvice);
        await AdviceHttp.FollowAsync(
            await AdviceHttp.AccountAsync(world), await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20"));
        var byHand = await RaiseAsync(world.TenantAdmin.AccessToken, customer);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        var last = await RaiseAsync(token, customer);
        var open = IdsOf((await ReviewAsync(token, customer)).GetProperty("reasons").EnumerateArray());
        open.Length.ShouldBe(3);
        open[0].ShouldBe(byHand);

        var decision = await DecideAsync(token, customer, open[1], open[0]);

        var review = await ReviewAsync(token, customer);
        IdsOf(review.GetProperty("reasons").EnumerateArray()).ShouldBe([last]);
        review.GetProperty("due").GetBoolean().ShouldBeTrue();
        var closed = await ReasonsAsync(token, customer, "status=Closed");
        IdsOf(closed).ShouldBe([open[1], open[0]]);
        IdsOf(await AdviceHttp.LinesAsync(token, Firm + "?status=Closed")).ShouldBe([open[0], open[1]]);
        IdsOf(await AdviceHttp.LinesAsync(token, Firm + "?status=Open")).ShouldBe([last]);
        foreach (var item in closed)
        {
            AdviceHttp.TextOf(item, "status").ShouldBe("Closed");
            var how = item.GetProperty("closed");
            AdviceHttp.Names(how).ShouldBe(["how", "by", "at", "adviceRecord", "decision"]);
            AdviceHttp.TextOf(how, "how").ShouldBe("Decision");
            how.GetProperty("decision").GetGuid().ShouldBe(decision);
            how.GetProperty("adviceRecord").ValueKind.ShouldBe(JsonValueKind.Null);
            IdOf(how.GetProperty("by")).ShouldBe(world.Adviser.PublicId);
            AdviceHttp.TextOf(how.GetProperty("by"), "name").ShouldBe(world.Adviser.Name);
        }

        var line = (await AdviceHttp.LinesAsync(token, DecisionsPath(customer))).ShouldHaveSingleItem();
        AdviceHttp.Names(line).ShouldBe(["id", "by", "at", "note", "reasons", "factFindVersion", "assessment"]);
        IdOf(line).ShouldBe(decision);
        IdOf(line.GetProperty("by")).ShouldBe(world.Adviser.PublicId);
        AdviceHttp.TextOf(line, "note").ShouldBe(DecisionNote);
        line.GetProperty("reasons").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([open[0], open[1]]);
        line.GetProperty("factFindVersion").ValueKind.ShouldBe(JsonValueKind.Null);
        line.GetProperty("assessment").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("lastDecisionAt").GetRawText().ShouldBe(line.GetProperty("at").GetRawText());

        // R29: the same call again names closed reasons. R7: and the check does not bring the closed fact back.
        await AdviceHttp.ShouldBeRefusedAsync(
            await PostAsync(token, customer, new { reasons = open[..2], note = DecisionNote }), "Reasons", ReasonsMessage);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        (await RowsAsync()).ShouldBe(3);

        var second = await DecideAsync(world.TenantAdmin.AccessToken, customer, last);
        IdsOf(await AdviceHttp.LinesAsync(token, DecisionsPath(customer))).ShouldBe([second, decision]);
        IdsOf(await AdviceHttp.LinesAsync(token, DecisionsPath(customer) + "?page=2&pageSize=1")).ShouldBe([decision]);
        await AdviceHttp.Send(HttpMethod.Get, DecisionsPath(customer) + "?pageSize=101", token).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await ReviewAsync(token, customer)).GetProperty("due").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AWrongDecision_IsRefusedAtItsField_AndClosesNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var own = await RaiseAsync(admin, customer);
        var others = await RaiseAsync(admin, world.OtherCustomer.PublicId);
        foreach (var reasons in new Guid[]?[] { null, [own, own], [own, others], [own, Guid.NewGuid()] })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await PostAsync(admin, customer, new { reasons, note = DecisionNote }), "Reasons", ReasonsMessage);
        }

        foreach (var note in new[] { null, "  ", new string('n', 2001) })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await PostAsync(admin, customer, new { reasons = new[] { own }, note }), "Note",
                "Note is required and must be at most 2000 characters.");
        }

        await PostAsync(admin, customer, new { reasons = new[] { own }, note = DecisionNote, assessment = own })
            .ShouldBeAsync(HttpStatusCode.BadRequest);
        (await StoredAsync(customer)).ShouldHaveSingleItem().Status.ShouldBe(AdviceReviewReasonStatus.Open);
        (await DecisionsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task ADecisionWithNoReason_IsTaken_OnlyForACustomerWithAdviceThatIsLookedAt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20");
        await GivenAsync(world, portfolio, Today, "Declined");
        await RaiseAsync(token, customer);

        await AdviceHttp.ShouldBeRefusedAsync(
            await PostAsync(token, customer, new { reasons = Array.Empty<Guid>(), note = DecisionNote }), "Reasons",
            "Name a reason, or give the customer advice first.");
        (await DecisionsAsync()).ShouldBe(0);

        // R26: this give closes the reason above, so the open one that the decision does not name is raised after it.
        await GivenAsync(world, portfolio, Today);
        await RaiseAsync(token, customer);
        await DecideAsync(token, customer);
        (await AdviceHttp.LinesAsync(token, DecisionsPath(customer))).ShouldHaveSingleItem().GetProperty("reasons").GetArrayLength().ShouldBe(0);
        (await ReviewAsync(token, customer)).GetProperty("due").GetBoolean().ShouldBeTrue();
    }

    /// <summary>R29: a line on the account answers such a reason, so a person cannot close it from the review while it holds.</summary>
    [Test]
    public async Task ADecision_DoesNotCloseAnAccountOnAdviceNoLongerInForce_UntilTheLinkReadsSomethingElse()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var account = await AdviceHttp.AccountAsync(world);
        await AdviceHttp.FollowAsync(account, await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20"));
        var (first, recommendation) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Keep", account, null);
        await AssignmentAdviceHttp.LinkAsync(token, account, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        var (later, _) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Keep", account, null, replaces: first);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        var notInForce = IdOf((await ReviewAsync(token, customer)).GetProperty("reasons").EnumerateArray().ShouldHaveSingleItem());
        var byHand = await RaiseAsync(token, customer);

        await AdviceHttp.ShouldBeRefusedAsync(
            await PostAsync(token, customer, new { reasons = new[] { byHand, notInForce }, note = DecisionNote }), "Reasons",
            "An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none.");

        (await ReviewAsync(token, customer)).GetProperty("reasons").GetArrayLength().ShouldBe(2);
        (await DecisionsAsync()).ShouldBe(0);
        await DecideAsync(token, customer, byHand);

        // The first record is in force again, and the account follows it.
        await AssignmentAdviceHttp.WithdrawAsync(token, customer, later);
        await DecideAsync(token, customer, notInForce);
        (await ReviewAsync(token, customer)).GetProperty("due").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ADecision_KeepsTheFactFindVersionAndTheAssessment_AndTheNextWriteStartsAnother()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var before = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Kiri));
        var current = await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));

        await DecideAsync(token, customer, await RaiseAsync(token, customer));

        var line = (await AdviceHttp.LinesAsync(token, DecisionsPath(customer))).ShouldHaveSingleItem();
        line.GetProperty("factFindVersion").GetInt32().ShouldBe(1);
        line.GetProperty("assessment").GetGuid().ShouldBe(current);
        var kept = await FactFindHttp.GetAsync(token, customer);
        kept.GetProperty("kept").GetBoolean().ShouldBeTrue();
        FactFindHttp.Versions(kept).ShouldBe([(1, line.GetProperty("at").GetDateTimeOffset())]);

        var stale = await FactFindHttp.PutAsync(token, customer, FactFindHttp.FullBody(FactFindHttp.RowVersionOf(before)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).ShouldContain("stale_row_version");

        var next = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody(FactFindHttp.RowVersionOf(kept)));
        next.GetProperty("version").GetInt32().ShouldBe(2);
        next.GetProperty("kept").GetBoolean().ShouldBeFalse();
        (await AdviceHttp.LinesAsync(token, DecisionsPath(customer))).Single().GetProperty("factFindVersion").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ADecision_MovesTheNextReviewOfEveryRecord_AndTheGateOfTheAssignStillCountsFromTheGivenDay()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await AdviceReviewDb.SetAsync(world.Tenant, 1, null);
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20");
        var (_, recommendation) = await GivenAsync(world, portfolio, Today.AddDays(-50), "Accepted");
        await GivenAsync(world, portfolio, Today.AddDays(-20));
        (await DaysAsync()).ShouldBe(
        [
            (Day(Today.AddDays(-20)), Day(Today.AddDays(-20).AddMonths(1))),
            (Day(Today.AddDays(-50)), Day(Today.AddDays(-50).AddMonths(1)))
        ]);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        var due = (await ReviewAsync(token, customer)).GetProperty("reasons").EnumerateArray().ShouldHaveSingleItem();

        await DecideAsync(token, customer, IdOf(due));

        (string, string) moved = (Day(Today), Day(Today.AddMonths(1)));
        (await DaysAsync()).ShouldBe([moved, moved]);
        var next = new DateTimeOffset(Today.AddMonths(1), new TimeOnly(16, 30), TimeSpan.Zero);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, next.AddDays(-1))).ShouldBeEmpty();
        (await AdviceReviewDb.CheckAtAsync(world.Customer, next)).Count.ShouldBe(2);

        // R9: a decision does not make a record younger for the gate.
        await AssignmentAdviceHttp.SetAsync(world.Tenant, needsAdvice: true, months: 1);
        var refused = await AssignmentAdviceHttp.AssignAsync(token, await AdviceHttp.AccountAsync(world), portfolio, recommendation);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).ShouldContain("advice_required");

        async Task<(string, string)[]> DaysAsync() => (await ReviewAsync(token, customer)).GetProperty("records").EnumerateArray()
            .Select(record => (AdviceHttp.TextOf(record, "lastReviewedOn")!, AdviceHttp.TextOf(record, "nextReviewOn")!)).ToArray();
    }

    [Test]
    public async Task OnlyAHolderOfAdviceManage_InScopeOfTheCustomer_Decides_AndEveryReaderReadsIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var customer = world.OtherCustomer.PublicId;
        var body = new { reasons = new[] { await RaiseAsync(world.TenantAdmin.AccessToken, customer) }, note = DecisionNote };

        await PostAsync(null, customer, body).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { officer, system, world.OtherCustomerToken.AccessToken })
        {
            await PostAsync(token, customer, body).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.AdviserToken.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            await PostAsync(token, customer, body).ShouldBeAsync(HttpStatusCode.NotFound);
            await AdviceHttp.Send(HttpMethod.Get, DecisionsPath(customer), token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        // A reason of another Tenant is no reason of this Customer.
        await AdviceHttp.ShouldBeRefusedAsync(
            await PostAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, body), "Reasons", ReasonsMessage);
        (await DecisionsAsync()).ShouldBe(0);

        await CreatedAsync(await PostAsync(world.TenantAdmin.AccessToken, customer, body));
        (await AdviceHttp.LinesAsync(officer, DecisionsPath(customer))).ShouldHaveSingleItem();
        await AdviceHttp.Send(HttpMethod.Get, DecisionsPath(customer), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { system, world.OtherCustomerToken.AccessToken })
        {
            await AdviceHttp.Send(HttpMethod.Get, DecisionsPath(customer), token).ShouldBeAsync(HttpStatusCode.Forbidden);
        }
    }

    private static Task<int> DecisionsAsync() =>
        AdviceHttp.InDatabaseAsync(db => db.AdviceReviewDecisions.IgnoreQueryFilters().CountAsync());
}
