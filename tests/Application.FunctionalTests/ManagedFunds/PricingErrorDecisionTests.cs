using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R1, R21 to R24, R36 and R41 (docs/features/fund-pricing-errors.md): two people say what an error is,
/// the follow-up of the firm, and who may do what.</summary>
[Parallelizable]
public class PricingErrorDecisionTests : TestBase
{
    private const string Reason = "Both days are above the threshold.";

    /// <summary>A fund whose Tuesday to Thursday are priced at 1.0000 and dealt, with a draft on the Tuesday.</summary>
    private static async Task<(FundUnitWorld World, Guid Id)> DraftAsync(object? with = null)
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.RunAsync(3);
        return (world, await RecordAsync(world.Admin, world.FundId, Body(with, (Day(1), 990_000m))));
    }

    private static List<string?> Allowed(JsonElement item) => item.GetProperty("allowed").EnumerateArray().Select(step => step.GetString()).ToList();

    [Test]
    public async Task AMaterialError_IsProposedByOnePerson_AndApprovedByAnother()
    {
        var (world, id) = await DraftAsync();
        Task<HttpResponseMessage> StepAs(string token, string step, object? with = null) => StepAsync(token, world.FundId, id, step, with);
        await FundHttp.ShouldRefuseAsync(await StepAs(world.SecondAdmin, "approve"), "", "This pricing error does not wait for approval.");
        await FundHttp.ShouldRefuseAsync(await StepAs(world.Admin, "withdraw"), "", "This pricing error does not wait for approval.");

        (await StepAs(world.Admin, "propose", new { outcome = "material", reason = $" {Reason} " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var proposed = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(proposed, "status"), FundHttp.Text(proposed, "approvedAt")).ShouldBe(("Proposed", null));
        Allowed(proposed).ShouldBe(["Withdraw", "Approve"]);
        var proposal = proposed.GetProperty("proposal");
        Fields(proposal).ShouldBe(["outcome", "reason", "proposedBy", "proposedAt"]);
        (FundHttp.Text(proposal, "outcome"), FundHttp.Text(proposal, "reason"), FundHttp.Text(proposal.GetProperty("proposedBy"), "name"))
            .ShouldBe(("Material", Reason, "Tess Admin"));
        const string changed = "This pricing error is Proposed and cannot be changed.";
        await FundHttp.ShouldRefuseAsync(await ChangeAsync(world.Admin, world.FundId, id, Body(null, (Day(2), 990_000m))), "", changed);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Delete, Path(world.FundId, id), world.Admin), "", "This pricing error is Proposed and cannot be deleted.");
        await FundHttp.ShouldRefuseAsync(
            await StepAs(world.Admin, "propose", new { outcome = "Material", reason = Reason }), "", "This pricing error is Proposed and cannot be proposed.");
        await FundHttp.ShouldRefuseAsync(await StepAs(world.Admin, "approve"), "", "A pricing error is approved by a second person.");

        // R21: withdrawn by anyone who may write, it is a draft again with no proposal.
        (await StepAs(world.SecondAdmin, "withdraw")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var withdrawn = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(withdrawn, "status"), withdrawn.GetProperty("proposal").ValueKind).ShouldBe(("Draft", JsonValueKind.Null));

        await DecideAsync(world.Fund, id);
        var approved = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(approved, "status"), FundHttp.Text(approved.GetProperty("approvedBy"), "name"), Flag(approved, "settled")).ShouldBe(("Approved", "Tia Admin", false));
        approved.GetProperty("approvedAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        Allowed(approved).ShouldBeEmpty();
        await FundHttp.ShouldRefuseAsync(await StepAs(world.Admin, "withdraw"), "", "This pricing error does not wait for approval.");
        FundHttp.Text(approved.GetProperty("firmPayment"), "status").ShouldBe("None");
    }

    [Test]
    public async Task AProposal_KeepsItsShape_AndAMaterialOneNeedsTheTextOfTheNotice()
    {
        var (world, id) = await DraftAsync(new { noticeText = (string?)null });
        Task<HttpResponseMessage> ProposeAsync(object with) => StepAsync(world.Admin, world.FundId, id, "propose", with);

        await FundHttp.ShouldRefuseAsync(
            await ProposeAsync(new { outcome = "Material", reason = Reason }), "NoticeText",
            "Write what the notice tells a unit holder before the error is proposed as material.");
        await FundHttp.ShouldRefuseAsync(
            await ProposeAsync(new { outcome = "Small", reason = Reason }), "Outcome", "Outcome must be Material or NotMaterial.");
        foreach (var reason in new[] { null, " ", new string('r', 501) })
        {
            await FundHttp.ShouldRefuseAsync(await ProposeAsync(new { outcome = "NotMaterial", reason }), "Reason", "Reason must be 1 to 500 characters.");
        }

        foreach (var step in new[] { "propose", "withdraw", "approve", "follow-up" })
        {
            var body = new { outcome = "NotMaterial", reason = Reason, rowVersion = (string?)null };
            (await FundHttp.JsonAsync(await StepAsync(world.Admin, world.FundId, id, step, body), HttpStatusCode.BadRequest))
                .GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(["RowVersion"], step);
            var stale = await StepAsync(world.Admin, world.FundId, id, step, new { body.outcome, body.reason, rowVersion = DealingHttp.StaleRowVersion });
            stale.StatusCode.ShouldBe(HttpStatusCode.Conflict, step);
            (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        }
    }

    /// <summary>R23: it leaves the record and nothing else, and its day is free for a later error.</summary>
    [Test]
    public async Task AnErrorThatIsNotMaterial_FreesItsDays_AndNeverChanges()
    {
        var (world, id) = await DraftAsync(new { noticeText = (string?)null });

        await DecideAsync(world.Fund, id, "NotMaterial");

        var item = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "status"), Flag(item, "settled"), FundHttp.Text(item.GetProperty("proposal"), "outcome")).ShouldBe(("NotMaterial", false, "NotMaterial"));
        Allowed(item).ShouldBeEmpty();
        (await CheckAsync(world.Admin, world.FundId, Day(1))).GetProperty("pricingErrorId").ValueKind.ShouldBe(JsonValueKind.Null);
        await FundHttp.ShouldRefuseAsync(
            await StepAsync(world.Admin, world.FundId, id, "propose", new { outcome = "Material", reason = Reason }), "",
            "This pricing error is NotMaterial and cannot be proposed.");

        var later = await RecordAsync(world.Admin, world.FundId, Body(null, (Day(1), 990_000m)));
        FundHttp.Text(await CheckAsync(world.Admin, world.FundId, Day(1)), "pricingErrorId").ShouldBe(later.ToString());
    }

    /// <summary>R41: the latest last day first, then the newest; and the errors that still wait for something.</summary>
    [Test]
    public async Task TheList_IsSorted_AndTakesItsFilters()
    {
        var (world, first) = await DraftAsync();
        await DecideAsync(world.Fund, first, "NotMaterial");
        var second = await RecordAsync(world.Admin, world.FundId, Body(null, (Day(1), 1_010_000m)));
        var third = await RecordAsync(world.Admin, world.FundId, Body(null, (Day(3), 990_000m), (Day(2), 1_030_000m)));
        await DecideAsync(world.Fund, third);
        async Task<List<Guid>> IdsAsync(string query = "") =>
            (await ListAsync(world.Admin, world.FundId, query)).Select(item => item.GetProperty("id").GetGuid()).ToList();

        (await IdsAsync()).ShouldBe([third, second, first]);
        (await IdsAsync("?open=true")).ShouldBe([third, second]);
        (await IdsAsync("?status=approved,%20NotMaterial")).ShouldBe([third, first]);
        (await IdsAsync("?status=Applied")).ShouldBeEmpty();
        (await IdsAsync("?page=2&pageSize=2")).ShouldBe([first]);

        // Of the day whose difference is the largest, with its sign: the Wednesday was priced too low.
        var item = (await ListAsync(world.Admin, world.FundId))[0];
        (Number(item, "largestErrorPercent"), Number(item, "dayCount"), Number(item, "dealCount"), Number(item, "firmPaymentAmount")).ShouldBe((-2.91m, 2m, 0m, 0m));
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, Path(world.FundId) + "?status=Open", world.Admin), "Status",
            "Status must be one or more of Draft, Proposed, Approved, Applied, NotMaterial, comma-separated.");
        (await TenantHttp.Send(HttpMethod.Get, Path(world.FundId) + "?pageSize=101", world.Admin)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>R24: words of the firm, in any status, by one person. They change no figure.</summary>
    [Test]
    public async Task TheFollowUp_IsWrittenInAnyStatus_AndIsReplacedAsAWhole()
    {
        var (world, id) = await DraftAsync();
        Task<HttpResponseMessage> FollowUpAsync(object with) => StepAsync(world.Admin, world.FundId, id, "follow-up", with);
        const string day = "CorrectedOn must be on or after the first day of the error and not after today (UTC).";

        (await FollowUpAsync(new { correctedOn = Day(2), preventionSteps = " Checked each morning. " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var item = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "correctedOn"), FundHttp.Text(item, "preventionSteps"), FundHttp.Text(item, "status")).ShouldBe((Text(Day(2)), "Checked each morning.", "Draft"));

        await FundHttp.ShouldRefuseAsync(await FollowUpAsync(new { correctedOn = Day(0) }), "CorrectedOn", day);
        await FundHttp.ShouldRefuseAsync(await FollowUpAsync(new { correctedOn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1) }), "CorrectedOn", day);
        foreach (var steps in new[] { " ", new string('s', 2_001) })
        {
            await FundHttp.ShouldRefuseAsync(await FollowUpAsync(new { preventionSteps = steps }), "PreventionSteps", "PreventionSteps must be 1 to 2000 characters.");
        }

        // R12: the first day of the error cannot move past the day its cause was put right.
        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(world.Admin, world.FundId, id, Body(null, (Day(3), 990_000m))), "Days",
            $"The cause was put right on {Text(Day(2))}, before the first day of the error. Change the follow-up first.");

        await DecideAsync(world.Fund, id, "NotMaterial");
        (await FollowUpAsync(new { })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cleared = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(cleared, "correctedOn"), FundHttp.Text(cleared, "preventionSteps"), FundHttp.Text(cleared, "status")).ShouldBe((null, null, "NotMaterial"));
    }

    /// <summary>R1 on every route of an error, and an error that is not of the fund in the path.</summary>
    [Test]
    public async Task EachRole_AndEachTenant_OnEveryRoute()
    {
        var (world, id) = await DraftAsync();
        var south = await FundWorld.ForAsync("South Co", "south-co");
        var other = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, other, new { symbol = "NGF" });
        var body = Body(new { rowVersion = DealingHttp.StaleRowVersion }, (Day(2), 990_000m));
        var step = new { rowVersion = DealingHttp.StaleRowVersion, outcome = "Material", reason = Reason };

        (HttpMethod Method, string Tail, object? Body)[] reads = [(HttpMethod.Get, "", null), (HttpMethod.Get, "/deals", null), (HttpMethod.Get, "/compensation-lines", null)];
        (HttpMethod Method, string Tail, object? Body)[] writes =
        [
            (HttpMethod.Put, "", body), (HttpMethod.Post, "/propose", step), (HttpMethod.Post, "/withdraw", step), (HttpMethod.Post, "/approve", step),
            (HttpMethod.Put, "/follow-up", step), (HttpMethod.Delete, "", null)
        ];
        foreach (var (method, rest, sent) in reads.Concat(writes))
        {
            var isRead = method == HttpMethod.Get;
            async Task<HttpStatusCode> SendAsync(string? token, Guid fundId, Guid errorId) =>
                (await TenantHttp.Send(method, Path(fundId, errorId) + rest, token, sent)).StatusCode;
            var route = $"{method} {rest}";

            (await SendAsync(null, world.FundId, id)).ShouldBe(HttpStatusCode.Unauthorized, route);
            foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
            {
                (await SendAsync(token, world.FundId, id)).ShouldBe(HttpStatusCode.Forbidden, route);
            }

            foreach (var token in new[] { world.Fund.Officer, world.Fund.System })
            {
                (await SendAsync(token, world.FundId, id)).ShouldBe(isRead ? HttpStatusCode.OK : HttpStatusCode.Forbidden, route);
            }

            // Another Tenant, another fund of this one, and no such error.
            (await SendAsync(south.Admin, world.FundId, id)).ShouldBe(HttpStatusCode.NotFound, route);
            (await SendAsync(world.Admin, other, id)).ShouldBe(HttpStatusCode.NotFound, route);
            (await SendAsync(world.Admin, world.FundId, Guid.NewGuid())).ShouldBe(HttpStatusCode.NotFound, route);
        }

        (await TenantHttp.Send(HttpMethod.Get, Path(world.FundId), south.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostAsync(south.Admin, world.FundId, Body(null, (Day(2), 990_000m)))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostAsync(world.Fund.Officer, world.FundId, Body(null, (Day(2), 990_000m)))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreach (var path in new[] { Path(world.FundId), Path(world.FundId, id), Path(world.FundId, id, "deals"), Path(world.FundId, id, "compensation-lines") })
        {
            await FundHttp.ShouldRefuseAsync(
                await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={world.Fund.Tenant.PublicId}", world.Admin), "TenantId", "TenantId cannot be set.");
        }

        (await ItemAsync(world.Admin, world.FundId, id)).GetProperty("id").GetGuid().ShouldBe(id);
    }
}
