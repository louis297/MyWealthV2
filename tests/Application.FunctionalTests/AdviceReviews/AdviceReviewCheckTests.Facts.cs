using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>R12 to R15: the fact find and the risk profile that advice rests on.</summary>
public partial class AdviceReviewCheckTests
{
    private static async Task WriteFactFindAsync(NominatedWorld world)
    {
        var token = world.AdviserToken.AccessToken;
        var item = await FactFindHttp.GetAsync(token, world.Customer.PublicId);
        await FactFindHttp.SaveAsync(token, world.Customer.PublicId, FactFindHttp.FullBody(FactFindHttp.RowVersionOf(item)));
    }

    /// <summary>Records an assessment stated today with the profile the answers of Riley give, or with another one.</summary>
    private static Task<Guid> AssessAsync(NominatedWorld world, string? profile = null, DateOnly? statedOn = null) =>
        RiskProfileHttp.RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, RiskProfileHttp.AssessmentBody(
            RiskProfileHttp.Riley, profile, profile is null ? null : "The customer asked for less risk.", statedOn: Day(statedOn ?? Today)));

    private static Task WithdrawAssessmentAsync(NominatedWorld world, Guid assessment) =>
        RiskProfileHttp.Send(
                HttpMethod.Post, RiskProfileHttp.WithdrawPath(world.Customer.PublicId, assessment), world.AdviserToken.AccessToken,
                new { note = "Recorded by mistake." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

    /// <summary>Has the Customer checked by their Adviser and returns the open reasons, each as its kind, the title of its record
    /// and its detail.</summary>
    private static async Task<(string Kind, string? Record, string Detail)[]> FoundAsync(NominatedWorld world)
    {
        var token = world.AdviserToken.AccessToken;
        await CheckAsync(token, world.Customer.PublicId);
        return (await ReviewAsync(token, world.Customer.PublicId)).GetProperty("reasons").EnumerateArray()
            .Select(item => (
                AdviceHttp.TextOf(item, "kind")!,
                item.GetProperty("adviceRecord") is { ValueKind: JsonValueKind.Object } record ? AdviceHttp.TextOf(record, "title") : null,
                item.GetProperty("detail").GetRawText()))
            .ToArray();
    }

    [Test]
    public async Task AFactFindWrittenAgainAfterTheAdvice_IsAReason_OncePerVersion_AndChangesNothingOfTheAdvice()
    {
        var world = await NominatedWorld.CreateAsync();
        await WriteFactFindAsync(world);
        await GivenAsync(world);
        (await FoundAsync(world)).ShouldBeEmpty();

        await WriteFactFindAsync(world);
        var before = await AdviceReviewDb.RowVersionsAsync();
        (string, string?, string) changed = ("FactFindChanged", AdviceHttp.Title, """{"fromVersion":1,"toVersion":2}""");
        (await FoundAsync(world)).ShouldBe([changed]);
        (await FoundAsync(world)).ShouldBe([changed]);

        (await AdviceReviewDb.RowVersionsAsync()).ShouldBe(before);

        // R12: a second write of the same working version is the same fact.
        await WriteFactFindAsync(world);
        (await FoundAsync(world)).ShouldBe([changed]);
    }

    [Test]
    public async Task AFactFindFirstWrittenAfterAdviceThatRestsOnNone_IsAReason_UnlessTheFirmTookTheNameOff()
    {
        var world = await NominatedWorld.CreateAsync();
        await GivenAsync(world);
        await WriteFactFindAsync(world);

        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.RiskProfileChanged);
        (await FoundAsync(world)).ShouldBeEmpty();

        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.FactFindChanged);
        (await FoundAsync(world)).ShouldBe([("FactFindChanged", AdviceHttp.Title, """{"fromVersion":null,"toVersion":1}""")]);
    }

    [Test]
    public async Task AnotherRiskProfile_IsAReason_AndALaterAssessmentThatSetsTheSame_IsNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var first = await AssessAsync(world);
        await GivenAsync(world);
        await AssessAsync(world);
        (await FoundAsync(world)).ShouldBeEmpty();

        var balanced = await AssessAsync(world, "Balanced");
        (string, string?, string) toBalanced =
            ("RiskProfileChanged", AdviceHttp.Title, $$"""{"from":"Growth","to":"Balanced","assessment":"{{balanced}}"}""");
        (await FoundAsync(world)).ShouldBe([toBalanced]);

        // R7: a second assessment of another profile is a new fact, whatever it sets.
        var again = await AssessAsync(world, "Balanced");
        (await FoundAsync(world)).ShouldBe(
            [toBalanced, ("RiskProfileChanged", AdviceHttp.Title, $$"""{"from":"Growth","to":"Balanced","assessment":"{{again}}"}""")]);
        first.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task ARiskProfileThatCameAfterTheAdvice_IsAReason_AndSoIsOneThatIsGone_UnlessTheFirmTookTheNameOff()
    {
        var world = await NominatedWorld.CreateAsync();
        await GivenAsync(world, "Rests on none");
        var assessment = await AssessAsync(world);
        await GivenAsync(world, "Rests on Growth");
        (await FoundAsync(world)).ShouldBe(
            [("RiskProfileChanged", "Rests on none", $$"""{"from":null,"to":"Growth","assessment":"{{assessment}}"}""")]);

        // R15: no setting turns the withdrawn assessment off.
        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        await WithdrawAssessmentAsync(world, assessment);
        (await FoundAsync(world)).Skip(1).ShouldBe(
            [("AssessmentWithdrawn", "Rests on Growth", $$"""{"assessment":"{{assessment}}"}""")]);

        await AdviceReviewDb.SetAsync(world.Tenant, null, null, AdviceReviewReasonKind.RiskProfileChanged);
        (await FoundAsync(world)).Skip(2).ShouldBe(
            [("RiskProfileChanged", "Rests on Growth", """{"from":"Growth","to":null,"assessment":null}""")]);
        (await FoundAsync(world)).Length.ShouldBe(3);
    }

    /// <summary>R31: what a person had in front of them at a decision raises no reason after it, and a later change does.</summary>
    [Test]
    public async Task WhatADecisionKept_IsNoReason_AndALaterChangeIsOne_AgainstTheRecord()
    {
        var world = await NominatedWorld.CreateAsync();
        await WriteFactFindAsync(world);
        await AssessAsync(world);
        await GivenAsync(world);
        await WriteFactFindAsync(world);
        await AssessAsync(world, "Balanced");
        await DecideAsync(world);

        (await FoundAsync(world)).ShouldBeEmpty();
        await AssessAsync(world, "Balanced");
        (await FoundAsync(world)).ShouldBeEmpty();

        await WriteFactFindAsync(world);
        var conservative = await AssessAsync(world, "Conservative");
        (await FoundAsync(world)).ShouldBe(
            [
                ("FactFindChanged", AdviceHttp.Title, """{"fromVersion":1,"toVersion":3}"""),
                ("RiskProfileChanged", AdviceHttp.Title, $$"""{"from":"Growth","to":"Conservative","assessment":"{{conservative}}"}""")
            ],
            ignoreOrder: true);
    }

    /// <summary>R13: the person who decided before the give looked at other advice.</summary>
    [Test]
    public async Task ADecisionBeforeTheGive_DoesNotCountForThatRecord()
    {
        var world = await NominatedWorld.CreateAsync();
        await AssessAsync(world, "Balanced");
        await GivenAsync(world, "Earlier");
        await DecideAsync(world);
        await AssessAsync(world);
        await GivenAsync(world, "Later");
        await AssessAsync(world, "Balanced");

        (await FoundAsync(world)).Select(found => (found.Kind, found.Record)).ShouldBe([("RiskProfileChanged", "Later")]);
    }

    private static async Task DecideAsync(NominatedWorld world) =>
        await CreatedAsync(await AdviceHttp.Send(
            HttpMethod.Post, DecisionsPath(world.Customer.PublicId), world.AdviserToken.AccessToken,
            new { reasons = Array.Empty<Guid>(), note = "We looked at it and it stands." }));

    [Test]
    public async Task ARiskProfile_IsAskedAgain_OnTheDayTheMonthsHavePassed_ForACustomerWithAdviceThatIsLookedAt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var assessment = await AssessAsync(world, statedOn: Today.AddDays(-10));
        var due = Today.AddDays(-10).AddMonths(18);
        await AdviceReviewDb.SetAsync(world.Tenant, null, 18);

        // R14: with no record that is looked at there is no advice to look at again.
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due))).ShouldBeEmpty();
        await GivenAsync(world);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due.AddDays(-1)))).ShouldBeEmpty();
        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due))).ShouldBeEmpty();
        RiskProfileOf(await ReviewAsync(token, world.Customer.PublicId)).GetProperty("reviewOn").ValueKind.ShouldBe(JsonValueKind.Null);

        await AdviceReviewDb.SetAsync(world.Tenant, null, 18);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due))).ShouldHaveSingleItem().Kind
            .ShouldBe(AdviceReviewReasonKind.RiskProfileAge);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due.AddYears(5)))).ShouldBeEmpty();

        var review = await ReviewAsync(token, world.Customer.PublicId);
        var item = review.GetProperty("reasons").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("adviceRecord").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("detail").GetRawText().ShouldBe(
            $$"""{"assessment":"{{assessment}}","statedOn":"{{Day(Today.AddDays(-10))}}","dueOn":"{{Day(due)}}"}""");
        RiskProfileOf(review).GetRawText().ShouldBe(
            $$"""{"assessmentId":"{{assessment}}","profile":"Growth","statedOn":"{{Day(Today.AddDays(-10))}}","reviewOn":"{{Day(due)}}"}""");

        static JsonElement RiskProfileOf(JsonElement review)
        {
            review.GetProperty("riskProfile").ValueKind.ShouldBe(JsonValueKind.Object);
            return review.GetProperty("riskProfile");
        }
    }

    [Test]
    public async Task EachRecordThatIsLookedAt_GetsAReasonOfItsOwn_AndTheOthersNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await GivenAsync(world, "First");
        await GivenAsync(world, "Second");
        var declined = await GivenAsync(world, "Declined");
        await AdviceHttp.ActAsync(
                token, world.Customer.PublicId, declined, "decisions", AdviceHttp.DecisionBody("Declined", decidedOn: Day(Today)))
            .ShouldBeAsync(HttpStatusCode.NoContent);
        await GivenAsync(world, "Third", await GivenAsync(world, "Replaced"));
        await AssignmentAdviceHttp.WithdrawAsync(token, world.Customer.PublicId, await GivenAsync(world, "Withdrawn"));
        await AdviceHttp.OpenAsync(token, world.Customer.PublicId, AdviceHttp.TitleOnly("In preparation"));

        await WriteFactFindAsync(world);

        (await FoundAsync(world)).Select(found => (found.Kind, found.Record)).ShouldBe(
            [("FactFindChanged", "First"), ("FactFindChanged", "Second"), ("FactFindChanged", "Third")], ignoreOrder: true);
    }
}
