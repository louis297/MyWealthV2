using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R6, R7, R11 to R15, R22, R24, R25: the check of one Customer, for the kinds about an advice record
/// and about the Customer.</summary>
[Parallelizable]
public partial class AdviceReviewCheckTests : TestBase
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static DateTimeOffset At(DateOnly day) => new(day, new TimeOnly(16, 30), TimeSpan.Zero);

    /// <summary>A record of the Customer with a title of its own, given today.</summary>
    private static async Task<Guid> GivenAsync(NominatedWorld world, string title = AdviceHttp.Title, Guid? replaces = null)
    {
        var token = world.AdviserToken.AccessToken;
        var body = AdviceHttp.Body();
        body["title"] = title;
        body["scope"]!["explainedOn"] = Day(Today);
        if (replaces is { } earlier)
        {
            body["replaces"] = earlier;
            body["changeFromEarlier"] = "We looked at it again.";
        }

        var record = await AdviceHttp.OpenAsync(token, world.Customer.PublicId, body);
        await AdviceHttp.GiveAsync(token, world.Customer.PublicId, record, Day(Today));
        return record;
    }

    private static Task CheckAsync(string token, Guid customer) =>
        AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);

    [Test]
    public async Task ARecord_IsDue_OnTheDayTheMonthsOfTheFirmHavePassed_AndNotTheDayBefore()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await AdviceReviewDb.SetAsync(world.Tenant, 6, null);
        var record = await GivenAsync(world);
        var due = Today.AddMonths(6);

        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due.AddDays(-1)))).ShouldBeEmpty();
        var written = await AdviceReviewDb.CheckAtAsync(world.Customer, At(due));

        written.ShouldHaveSingleItem().Kind.ShouldBe(AdviceReviewReasonKind.ScheduledReview);
        (await AdviceReviewDb.CheckedAtAsync(world.Customer)).ShouldBe(At(due));
        var review = await ReviewAsync(token, world.Customer.PublicId);
        review.GetProperty("due").GetBoolean().ShouldBeTrue();
        review.GetProperty("checkedAt").GetDateTimeOffset().ShouldBe(At(due));
        var item = review.GetProperty("reasons").EnumerateArray().ShouldHaveSingleItem();
        AdviceHttp.TextOf(item, "kind").ShouldBe("ScheduledReview");
        item.GetProperty("raisedAt").GetDateTimeOffset().ShouldBe(At(due));
        item.GetProperty("detail").GetRawText().ShouldBe($$"""{"dueOn":"{{Day(due)}}"}""");
        item.GetProperty("raisedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("account").ValueKind.ShouldBe(JsonValueKind.Null);
        AdviceHttp.Names(item.GetProperty("adviceRecord")).ShouldBe(["id", "title", "givenOn"]);
        IdOf(item.GetProperty("adviceRecord")).ShouldBe(record);
        AdviceHttp.TextOf(item.GetProperty("adviceRecord"), "title").ShouldBe(AdviceHttp.Title);
        AdviceHttp.TextOf(item.GetProperty("adviceRecord"), "givenOn").ShouldBe(Day(Today));

        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(due.AddDays(1)))).ShouldBeEmpty();
        (await RowsAsync()).ShouldBe(1);
    }

    /// <summary>R11, R36: other months give another day, which says nothing new while the first review is still to be made.</summary>
    [Test]
    public async Task ARecordWithAnOpenScheduledReview_GetsNoSecondOne_WhenTheFirmChangesItsMonths()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await AdviceReviewDb.SetAsync(world.Tenant, 6, null);
        await GivenAsync(world);
        var due = (await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddMonths(6)))).ShouldHaveSingleItem();

        await AdviceReviewDb.SetAsync(world.Tenant, 3, null);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddMonths(7)))).ShouldBeEmpty();

        // Once it is closed, the next day is a new fact.
        await CreatedAsync(await AdviceHttp.Send(
            HttpMethod.Post, DecisionsPath(world.Customer.PublicId), token,
            new { reasons = new[] { due.PublicId }, note = "The goal and the time to it are as before." }));
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddMonths(7)))).ShouldHaveSingleItem().Kind
            .ShouldBe(AdviceReviewReasonKind.ScheduledReview);
    }

    [Test]
    public async Task ACheckOnDemand_WritesItsTime_AlsoWhenItFindsNothing_AndForACustomerWithNoAdvice()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        await AdviceHttp.Send(HttpMethod.Post, CheckPath(world.Customer.PublicId), token).ShouldBeAsync(HttpStatusCode.NoContent);
        var first = await CheckedAtAsync();
        await CheckAsync(token, world.Customer.PublicId);
        var second = await CheckedAtAsync();

        first.ShouldBeGreaterThan(before);
        second.ShouldBeGreaterThan(first);
        (await RowsAsync()).ShouldBe(0);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(world.Customer.PublicId), token, new { at = "2030-01-01" })
            .ShouldBeAsync(HttpStatusCode.BadRequest);

        async Task<DateTimeOffset> CheckedAtAsync()
        {
            var at = (await ReviewAsync(token, world.Customer.PublicId)).GetProperty("checkedAt");
            at.ValueKind.ShouldBe(JsonValueKind.String);
            return at.GetDateTimeOffset();
        }
    }

    [Test]
    public async Task TheReview_ListsTheRecordsThatAreLookedAt_TheOneGivenLastFirst_WithTheirDays()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var undecided = await GivenAsync(world, "Undecided");
        var accepted = await GivenAsync(world, "Accepted");
        await DecideAsync(accepted, "Declined");
        await DecideAsync(accepted, "Accepted");
        var declined = await GivenAsync(world, "Declined");
        await DecideAsync(declined, "Declined");
        var replaced = await GivenAsync(world, "Replaced");
        var later = await GivenAsync(world, "Later", replaced);
        var withdrawn = await GivenAsync(world, "Withdrawn");
        await AssignmentAdviceHttp.WithdrawAsync(token, customer, withdrawn);
        await AdviceHttp.OpenAsync(token, customer, AdviceHttp.TitleOnly("In preparation"));

        var records = (await ReviewAsync(token, customer)).GetProperty("records").EnumerateArray().ToArray();

        IdsOf(records).ShouldBe([later, accepted, undecided]);
        AdviceHttp.Names(records[0]).ShouldBe(["id", "title", "givenOn", "lastReviewedOn", "nextReviewOn"]);
        AdviceHttp.TextOf(records[0], "title").ShouldBe("Later");
        records.ShouldAllBe(record =>
            AdviceHttp.TextOf(record, "givenOn") == Day(Today)
            && AdviceHttp.TextOf(record, "lastReviewedOn") == Day(Today)
            && AdviceHttp.TextOf(record, "nextReviewOn") == Day(Today.AddMonths(12)));

        // R6: and the check looks at those three only.
        var written = await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddMonths(12)));
        written.Select(reason => reason.Kind).ShouldBe(Enumerable.Repeat(AdviceReviewReasonKind.ScheduledReview, 3));

        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        (await ReviewAsync(token, customer)).GetProperty("records").EnumerateArray()
            .ShouldAllBe(record => record.GetProperty("nextReviewOn").ValueKind == JsonValueKind.Null);
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddYears(20)))).ShouldBeEmpty();

        Task DecideAsync(Guid record, string outcome) =>
            AdviceHttp.ActAsync(token, customer, record, "decisions", AdviceHttp.DecisionBody(outcome, decidedOn: Day(Today)))
                .ShouldBeAsync(HttpStatusCode.NoContent);
    }

    /// <summary>R6: the Customer stays with what they had, and the earlier record is replaced, so without the declined one nothing
    /// would be left to look at.</summary>
    [Test]
    public async Task ADeclinedRecord_ThatReplacesAnEarlierOne_IsLookedAt_FromItsOwnGivenDay()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var earlier = await GivenAsync(world, "Earlier");
        var declined = await GivenAsync(world, "Declined", earlier);
        await AdviceHttp.ActAsync(token, customer, declined, "decisions", AdviceHttp.DecisionBody("Declined", decidedOn: Day(Today)))
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var record = (await ReviewAsync(token, customer)).GetProperty("records").EnumerateArray().ShouldHaveSingleItem();

        IdOf(record).ShouldBe(declined);
        AdviceHttp.TextOf(record, "nextReviewOn").ShouldBe(Day(Today.AddMonths(12)));
        (await AdviceReviewDb.CheckAtAsync(world.Customer, At(Today.AddMonths(12)))).ShouldHaveSingleItem().Kind
            .ShouldBe(AdviceReviewReasonKind.ScheduledReview);
    }

    [Test]
    public async Task OnlyAHolderOfAdviceManage_InScopeOfTheCustomer_HasThemChecked()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var path = CheckPath(world.OtherCustomer.PublicId);

        await AdviceHttp.Send(HttpMethod.Post, path, null, new { }).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[]
                 {
                     officer, (await AccountHttp.SignInSystemAdmin()).AccessToken, world.OtherCustomerToken.AccessToken
                 })
        {
            await AdviceHttp.Send(HttpMethod.Post, path, token, new { }).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.AdviserToken.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            await AdviceHttp.Send(HttpMethod.Post, path, token, new { }).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await AdviceReviewDb.CheckedAtAsync(world.OtherCustomer)).ShouldBeNull();
        await CheckAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        (await AdviceReviewDb.CheckedAtAsync(world.OtherCustomer)).ShouldNotBeNull();
    }
}
