using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R25 to R29, R37: <c>POST …/review/no-update</c> and <c>GET …/review/decisions</c>.</summary>
[Parallelizable]
public class NoUpdateDecisionTests : TestBase
{
    private const string Note = "Scheduled review. Particulars confirmed with the customer by phone; rating stays.";

    private static async Task<NominatedWorld> ApprovedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    private static Task<HttpResponseMessage> DecideResponseAsync(string? accessToken, Guid customerId, object body) =>
        DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customerId), accessToken, body);

    private static async Task<Guid> DecideAsync(string accessToken, Guid customerId, params Guid[] reasons)
    {
        var response = await DecideResponseAsync(accessToken, customerId, new { reasons, note = Note });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement[]> DecisionsAsync(string accessToken, Guid customerId) =>
        (await ReviewHttp.GetJsonAsync(accessToken, ReviewHttp.DecisionsPath(customerId))).GetProperty("items").EnumerateArray().ToArray();

    /// <summary>Moves the approval of <paramref name="customerId"/> back by <paramref name="years"/>.</summary>
    private static async Task BackdateApprovalAsync(Guid customerId, int years)
    {
        var submission = (await DecisionHttp.StoredRecordAsync(customerId))!.ApprovedSubmission!.Id;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [DueDiligenceSubmissions] SET [DecidedAt] = DATEADD(year, {-years}, [DecidedAt]) WHERE [Id] = {submission}");
    }

    [Test]
    public async Task ATenantAdmin_ClosesAReason_WithADecision_ThatIsKeptWithTheApprovedNumber()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var reason = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer);
        var before = (await DecisionHttp.StoredRecordAsync(customer))!;

        var id = await DecideAsync(world.TenantAdmin.AccessToken, customer, reason);

        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("status").GetString().ShouldBe("Closed");
        var closed = item.GetProperty("closed");
        closed.GetProperty("how").GetString().ShouldBe("NoUpdate");
        closed.GetProperty("decision").GetGuid().ShouldBe(id);
        closed.GetProperty("submission").ValueKind.ShouldBe(JsonValueKind.Null);
        closed.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");

        var decision = (await DecisionsAsync(world.TenantAdmin.AccessToken, customer)).ShouldHaveSingleItem();
        decision.GetProperty("id").GetGuid().ShouldBe(id);
        decision.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        decision.GetProperty("submission").GetInt32().ShouldBe(1);
        decision.GetProperty("reasons").EnumerateArray().Select(value => value.GetGuid()).ShouldBe([reason]);
        decision.GetProperty("note").GetString().ShouldBe(Note);

        var after = (await DecisionHttp.StoredRecordAsync(customer))!;
        after.RowVersion.ShouldBe(before.RowVersion);
        after.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        after.ApprovedSubmission!.Number.ShouldBe(1);
        after.ApprovedSubmission.RiskRatingName.ShouldBe(before.ApprovedSubmission!.RiskRatingName);
    }

    [Test]
    public async Task ADecision_ClosesSeveralReasons_AndLeavesTheOthersOpen()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var first = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "First.");
        var second = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "Second.");
        var third = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "Third.");

        await DecideAsync(world.TenantAdmin.AccessToken, customer, first, second);

        var stored = await ReviewHttp.StoredAsync(customer);
        stored.Single(reason => reason.PublicId == third).Status.ShouldBe(ReviewReasonStatus.Open);
        stored.Where(reason => reason.PublicId != third).ShouldAllBe(reason => reason.ClosedHow == ReviewClosedHow.NoUpdate);
    }

    [Test]
    public async Task AnAdviser_Gets403_AndNothingIsWritten()
    {
        var world = await ApprovedWorldAsync();
        var reason = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await DecideResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, new { reasons = new[] { reason }, note = Note }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).Single().Status.ShouldBe(ReviewReasonStatus.Open);
    }

    [Test]
    public async Task AnAdviser_ReadsTheDecisions_WithoutTheNote()
    {
        var world = await ApprovedWorldAsync();
        var reason = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecideAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, reason);

        var decision = (await DecisionsAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ShouldHaveSingleItem();

        decision.TryGetProperty("note", out _).ShouldBeFalse();
        decision.GetProperty("reasons").EnumerateArray().Select(value => value.GetGuid()).ShouldBe([reason]);
    }

    [Test]
    public async Task AReasonOfAnotherCustomer_AClosedOne_AndAnUnknownId_AreRefusedAtReasons()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await DueDiligenceFixture.ApproveAsync(world.OtherCustomer.PublicId);
        var other = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var mine = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer);
        var closed = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer);
        await ReviewDb.CloseAsync(closed);

        foreach (var reasons in new Guid[][] { [mine, other], [closed], [Guid.NewGuid()], [mine, mine] })
        {
            var response = await DecideResponseAsync(world.TenantAdmin.AccessToken, customer, new { reasons, note = Note });
            (await DecisionHttp.ErrorsAtAsync(response, "Reasons")).ShouldBe(["Reasons must name open review reasons of this record."]);
        }

        (await ReviewHttp.StoredAsync(customer)).Single(reason => reason.PublicId == mine).Status.ShouldBe(ReviewReasonStatus.Open);
        (await DecisionsAsync(world.TenantAdmin.AccessToken, customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheSameCallTwice_IsRefusedTheSecondTime()
    {
        var world = await ApprovedWorldAsync();
        var reason = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await DecideAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, reason);

        var again = await DecideResponseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, new { reasons = new[] { reason }, note = Note });

        (await DecisionHttp.ErrorsAtAsync(again, "Reasons")).ShouldBe(["Reasons must name open review reasons of this record."]);
    }

    [Test]
    public async Task NoNote_AndAFieldTheRuleDoesNotName_Are400()
    {
        var world = await ApprovedWorldAsync();
        var reason = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await DecisionHttp.ErrorsAtAsync(
                await DecideResponseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, new { reasons = new[] { reason } }), "Note"))
            .ShouldBe([ReviewHttp.NoteMessage]);
        (await DecideResponseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId,
                new { reasons = new[] { reason }, note = Note, riskRating = "Low" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ACustomerWithNoApprovedRecord_IsRefusedAtStatus()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await DecideResponseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId,
            new { reasons = new[] { Guid.NewGuid() }, note = Note });

        (await DecisionHttp.ErrorsAtAsync(response, "Status")).ShouldBe([ReviewHttp.NotApprovedMessage]);
    }

    [Test]
    public async Task ACustomerOfAnotherTenant_Is404_AndNothingIsWritten()
    {
        var north = await ApprovedWorldAsync();
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");
        var reason = await ReviewHttp.RaiseAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId);

        (await DecideResponseAsync(south.TenantAdmin.AccessToken, north.Customer.PublicId, new { reasons = new[] { reason }, note = Note }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.DecisionsPath(north.Customer.PublicId), south.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await ReviewHttp.StoredAsync(north.Customer.PublicId)).Single().Status.ShouldBe(ReviewReasonStatus.Open);
    }

    [Test]
    public async Task ADecision_MovesTheLastReview_SoTheNextReviewCountsFromIt()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        await BackdateApprovalAsync(customer, 2);
        var now = DateTimeOffset.UtcNow;
        var scheduled = (await ReviewDb.CheckAtAsync(customer, now)).ShouldHaveSingleItem();

        await DecideAsync(world.TenantAdmin.AccessToken, customer, scheduled.PublicId);
        var decidedOn = DateOnly.FromDateTime(DateTime.UtcNow);

        (await ReviewDb.CheckAtAsync(customer, now.AddMinutes(1))).ShouldBeEmpty();
        var next = (await ReviewDb.CheckAtAsync(customer,
            new DateTimeOffset(decidedOn.AddMonths(12).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero))).ShouldHaveSingleItem();
        next.DueOn.ShouldBe(decidedOn.AddMonths(12));
    }

    [Test]
    public async Task AMatchThatStands_IsRefused_AndNothingIsWritten_AndOnceTakenBackItIsClosed()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var token = world.TenantAdmin.AccessToken;
        await ScreeningHttp.OwnSearchAsync(token, customer, party, [ScreeningHttp.Entry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer)).Single();
        var hitId = hit.GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hitId, "match"),
            token, new Dictionary<string, object?> { ["note"] = "Ours.", ["rowVersion"] = hit.GetProperty("rowVersion").GetString() }));
        await ReviewHttp.CheckAsync(token, customer);
        var match = (await ReviewHttp.StoredAsync(customer)).Single().PublicId;
        var other = await ReviewHttp.RaiseAsync(token, customer);

        var refused = await DecideResponseAsync(token, customer, new { reasons = new[] { other, match }, note = Note });

        (await DecisionHttp.ErrorsAtAsync(refused, "Reasons")).ShouldBe(
            ["A screening match is closed by the approval of a new submission, or by a no-update decision once the hit is no longer a match."]);
        (await ReviewHttp.StoredAsync(customer)).ShouldAllBe(reason => reason.Status == ReviewReasonStatus.Open);
        (await DecisionsAsync(token, customer)).ShouldBeEmpty();

        var matched = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer)).Single();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hitId, "reopen"),
            token, new Dictionary<string, object?> { ["note"] = "Not ours after all.", ["rowVersion"] = matched.GetProperty("rowVersion").GetString() }));

        await DecideAsync(token, customer, match);
        (await ReviewHttp.StoredAsync(customer)).Single(reason => reason.PublicId == match).Status.ShouldBe(ReviewReasonStatus.Closed);
    }
}
