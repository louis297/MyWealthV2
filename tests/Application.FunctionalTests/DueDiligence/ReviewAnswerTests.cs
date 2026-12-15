using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R23, R24, R37: a submit answers the open reasons, a return clears them, and an
/// approval closes them.</summary>
[Parallelizable]
public class ReviewAnswerTests : TestBase
{
    private static async Task<NominatedWorld> ApprovedWorldAsync() => (await DecisionHttp.ApprovedWorldAsync()).World;

    private static async Task<Guid[]> AnswersAsync(string accessToken, Guid customerId, int number) =>
        (await ReviewHttp.GetJsonAsync(accessToken, $"{DecisionHttp.SubmissionsPath(customerId)}/{number}"))
        .GetProperty("answers").EnumerateArray().Select(item => item.GetGuid()).ToArray();

    private static async Task<JsonElement> ReasonAsync(string accessToken, Guid customerId, Guid reasonId) =>
        (await ReviewHttp.ReasonsAsync(accessToken, customerId)).Single(item => item.GetProperty("id").GetGuid() == reasonId);

    /// <summary>Starts submission 2 and submits it, as Ann.</summary>
    private static async Task StartAndSubmitAsync(NominatedWorld world)
    {
        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
    }

    [Test]
    public async Task ASubmit_AnswersTheOpenReasons_AndAnApprovalClosesThem_WithTheSubmissionAndTheApprover()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var first = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "First.");
        var second = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer, "Second.");

        await StartAndSubmitAsync(world);

        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBe([first, second], ignoreOrder: true);
        (await ReasonAsync(world.AdviserToken.AccessToken, customer, first)).GetProperty("answeredBy").GetInt32().ShouldBe(2);

        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);

        var stored = await ReviewHttp.StoredAsync(customer);
        stored.ShouldAllBe(reason => reason.Status == ReviewReasonStatus.Closed && reason.ClosedHow == ReviewClosedHow.Approval);
        var closed = (await ReasonAsync(world.AdviserToken.AccessToken, customer, first)).GetProperty("closed");
        closed.GetProperty("how").GetString().ShouldBe("Approval");
        closed.GetProperty("submission").GetInt32().ShouldBe(2);
        closed.GetProperty("decision").ValueKind.ShouldBe(JsonValueKind.Null);
        closed.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        closed.GetProperty("at").GetDateTimeOffset().ShouldBe(
            (await DecisionHttp.StoredRecordAsync(customer))!.ApprovedSubmission!.DecidedAt!.Value, TimeSpan.FromMilliseconds(1));
        (await ReasonAsync(world.AdviserToken.AccessToken, customer, first)).GetProperty("answeredBy").ValueKind
            .ShouldBe(JsonValueKind.Null);
        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).Length.ShouldBe(2);
    }

    [Test]
    public async Task AReturn_ClearsTheAnswers_AndTheNextSubmitAnswersAgain()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var reason = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer);
        await StartAndSubmitAsync(world);

        await DecisionHttp.ReturnAsync(world.TenantAdmin.AccessToken, customer);

        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBeEmpty();
        (await ReasonAsync(world.AdviserToken.AccessToken, customer, reason)).GetProperty("answeredBy").ValueKind
            .ShouldBe(JsonValueKind.Null);
        (await ReviewHttp.StoredAsync(customer)).Single().Status.ShouldBe(ReviewReasonStatus.Open);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBe([reason]);
    }

    [Test]
    public async Task AReasonRaisedWhileTheSubmissionWaits_StaysOpenAfterTheApproval()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var before = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "Before.");
        await StartAndSubmitAsync(world);
        var during = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "During.");

        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);

        var stored = await ReviewHttp.StoredAsync(customer);
        stored.Single(reason => reason.PublicId == before).Status.ShouldBe(ReviewReasonStatus.Closed);
        stored.Single(reason => reason.PublicId == during).Status.ShouldBe(ReviewReasonStatus.Open);
        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBe([before]);
    }

    [Test]
    public async Task ADecline_ClosesNothing_AndKeepsWhatItAnswered()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var reason = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer);
        await StartAndSubmitAsync(world);

        await DecisionHttp.DeclineAsync(world.TenantAdmin.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).Single().Status.ShouldBe(ReviewReasonStatus.Open);
        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBe([reason]);
    }

    [Test]
    public async Task ASubmit_AnswersAReasonTheSubmitterMayNotRead_AndOnlyAReaderSeesItInAnswers()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var hidden = await ReviewHttp.AddAsync(customer, ReviewHttp.RatingNotOnList());
        var shown = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer);

        await StartAndSubmitAsync(world);

        (await AnswersAsync(world.TenantAdmin.AccessToken, customer, 2)).ShouldBe([hidden, shown], ignoreOrder: true);
        (await AnswersAsync(world.AdviserToken.AccessToken, customer, 2)).ShouldBe([shown]);
    }

    [Test]
    public async Task TheNextReviewDay_CountsFromTheNewApproval()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        await StartAndSubmitAsync(world);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);
        var approvedOn = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime);
        (await DecisionHttp.StoredRecordAsync(customer))!.ApprovedSubmission!.Number.ShouldBe(2);

        await ReviewDb.CheckAtAsync(customer, new DateTimeOffset(approvedOn.AddMonths(12).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));

        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        stored.DueOn.ShouldBe(approvedOn.AddMonths(12));
        (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).Single().GetProperty("submission").GetInt32()
            .ShouldBe(2);
    }
}
