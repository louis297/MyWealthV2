using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionHttp;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionRuns;

namespace MyWealthV2.Application.FunctionalTests.CorporateActions;

/// <summary>Dividends R67 to R70: two TenantAdmins end a dividend that went ex and that will not be paid as it is recorded.</summary>
[Parallelizable]
public class DividendEndTests : TestBase
{
    private const string Reason = "The company cancelled it on 9 Dec";

    /// <summary>A dividend of AAPL entered by hand, 7.20 a share in place of 0.72, that went ex on Ned 100 and Olga 10.</summary>
    private static async Task<(NominatedWorld World, Holders Holders, Guid Id)> WrongAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var holders = await HoldersAsync(world);
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateAsync(token, DividendBody(holders.InstrumentId, amount: 7.20m, exDate: Today));
        (await Send(HttpMethod.Post, $"{Root}/{id}/apply", token, new { rowVersion = await RowVersionAsync(token, id) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return (world, holders, id);
    }

    private static async Task ShouldRefuseAsync(Task<HttpResponseMessage> step, string message) =>
        (await ErrorsAsync(await step)).ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            error => error.Key.ShouldBe("Status"), error => error.Value.ShouldBe([message]));

    private static string? Text(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: not JsonValueKind.Null } value ? value.ToString() : null;

    private static string? Name(JsonElement item, string person) =>
        item.GetProperty(person) is { ValueKind: JsonValueKind.Object } value ? value.GetProperty("name").GetString() : null;

    /// <summary>The whole way of a dividend that was entered wrongly: nothing was booked from it, so it is Cancelled, its accounts can
    /// be closed, and the right one is entered with the same ex-date.</summary>
    [Test]
    public async Task ADividendThatNobodyWasPaid_IsEndedByTwoPeople_AndTheRightOneTakesItsExDate()
    {
        var (world, holders, id) = await WrongAsync();
        var (first, second) = (world.TenantAdmin.AccessToken, world.SecondTenantAdmin.AccessToken);
        (await ItemAsync(first, id)).GetProperty("end").ValueKind.ShouldBe(JsonValueKind.Null);

        (await EndStepAsync(first, id, "propose-end", $"  {Reason} ")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var proposed = await ItemAsync(second, id);
        var end = proposed.GetProperty("end");
        (Text(proposed, "status"), Text(end, "reason"), Name(end, "proposedBy")).ShouldBe(("Effective", Reason, "Tess Admin"));
        end.GetProperty("proposedAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        (Name(end, "approvedBy"), Text(end, "endedAt")).ShouldBe((null, null));
        await ShouldRefuseAsync(EndStepAsync(second, id, "propose-end", Reason), "Somebody already proposed to end this dividend.");
        await ShouldRefuseAsync(EndStepAsync(first, id, "approve-end"), "The end of a dividend is approved by a second person.");

        (await EndStepAsync(second, id, "approve-end")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var ended = await ItemAsync(first, id);
        (Text(ended, "status"), Text(ended, "cancelNote"), Text(ended, "appliedAt")).ShouldBe(("Cancelled", Reason, null));
        Text(ended, "effectiveAt").ShouldNotBeNull();
        (Name(ended, "cancelledBy"), Name(ended.GetProperty("end"), "proposedBy"), Name(ended.GetProperty("end"), "approvedBy"))
            .ShouldBe(("Tia Admin", "Tess Admin", "Tia Admin"));
        Text(ended.GetProperty("end"), "endedAt").ShouldNotBeNull();
        ended.GetProperty("payment").GetProperty("expectedAmount").GetDecimal().ShouldBe(0m);
        ended.GetProperty("entitlements").GetProperty("notApplied").GetInt32().ShouldBe(2);
        (await GetAsync(first, $"{Root}/{id}/entitlements")).GetProperty("items").EnumerateArray()
            .Select(item => (Text(item, "status"), Text(item, "reason"))).ShouldBe([("NotApplied", "Ended"), ("NotApplied", "Ended")]);
        (await RunApplyAsync()).ShouldBe(new(0, 0, 0));

        // R46: nothing waits on the account any more. R69: the ex-date is free.
        (await AccountClosureHttp.AccountAsync(first, holders.Ned)).GetProperty("pendingDividends").GetInt32().ShouldBe(0);
        await CustodialHttp.InsertManualTradeAsync(holders.Olga, "Sell", holders.InstrumentId, 10m);
        (await (await AccountClosureHttp.PostAsync(first, holders.Olga, AccountClosureHttp.Body())).Content.ReadAsStringAsync())
            .ShouldNotContain("A dividend is still to be paid on this account.");
        var right = await CreateAsync(first, DividendBody(holders.InstrumentId, amount: 0.72m, exDate: Today));
        right.ShouldNotBe(id);

        foreach (var step in new[] { "propose-end", "withdraw-end", "approve-end" })
        {
            await ShouldRefuseAsync(EndStepAsync(second, id, step, Reason), "This dividend is Cancelled and cannot be ended.");
        }
    }

    [Test]
    public async Task AProposal_MayBeWithdrawnByAnyTenantAdmin_AndLeavesNothing()
    {
        var (world, _, id) = await WrongAsync();
        var (first, second) = (world.TenantAdmin.AccessToken, world.SecondTenantAdmin.AccessToken);
        await ShouldRefuseAsync(EndStepAsync(first, id, "withdraw-end"), "Nobody proposed to end this dividend.");
        (await EndStepAsync(first, id, "propose-end", Reason)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await EndStepAsync(second, id, "withdraw-end")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await ItemAsync(first, id);
        (Text(item, "status"), Text(item, "end")).ShouldBe(("Effective", null));
        await ShouldRefuseAsync(EndStepAsync(second, id, "approve-end"), "Nobody proposed to end this dividend.");
    }

    [Test]
    public async Task AnEnd_NeedsAReason_ADividendThatWentEx_AndTheRowThatWasRead()
    {
        var (world, holders, id) = await WrongAsync();
        var token = world.TenantAdmin.AccessToken;
        foreach (var reason in new[] { null, "  ", new string('x', 201) })
        {
            (await ErrorsAsync(await EndStepAsync(token, id, "propose-end", reason)))["Reason"].ShouldBe(["Reason must be 1 to 200 characters."]);
        }

        foreach (var step in new[] { "propose-end", "withdraw-end", "approve-end" })
        {
            (await ErrorsAsync(await Send(HttpMethod.Post, $"{Root}/{id}/{step}", token, Body(step, null)))).ShouldContainKey("RowVersion");
            var stale = await Send(HttpMethod.Post, $"{Root}/{id}/{step}", token, Body(step, StaleRowVersion));
            stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await stale.Content.ReadAsStringAsync()).ShouldContain("stale_row_version");
        }

        var announced = await CreateAsync(token, DividendBody(holders.InstrumentId, exDate: Today.AddDays(5)));
        await ShouldRefuseAsync(EndStepAsync(token, announced, "propose-end", Reason), "This dividend is Announced and cannot be ended.");
        var split = await CreateAsync(token, CreateBody(holders.InstrumentId));
        await ShouldRefuseAsync(EndStepAsync(token, split, "propose-end", Reason), "Only a dividend can be ended.");

        static object Body(string step, string? rowVersion) =>
            step == "propose-end" ? new { rowVersion, reason = Reason } : new { rowVersion };
    }

    [Test]
    public async Task OnlyATenantAdminOfTheFirm_EndsItsDividend()
    {
        var (world, _, id) = await WrongAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        foreach (var step in new[] { "propose-end", "withdraw-end", "approve-end" })
        {
            object body = step == "propose-end" ? new { rowVersion = StaleRowVersion, reason = Reason } : new { rowVersion = StaleRowVersion };
            foreach (var (token, status) in new[]
                     {
                         (null, HttpStatusCode.Unauthorized), (world.AdviserToken.AccessToken, HttpStatusCode.Forbidden),
                         (world.CustomerToken.AccessToken, HttpStatusCode.Forbidden), (south.TenantAdmin.AccessToken, HttpStatusCode.NotFound)
                     })
            {
                (await Send(HttpMethod.Post, $"{Root}/{id}/{step}", token, body)).StatusCode.ShouldBe(status, step);
            }
        }
    }

    /// <summary>R67, R68: the payment came between the proposal and the approval, so nothing is left to end.</summary>
    [Test]
    public async Task APaymentThatComesFirst_IsPaid_AndTheProposalIsDropped()
    {
        var dividend = await DividendWorld.CreateAsync();
        var (first, second) = (dividend.TenantAdmin, dividend.World.SecondTenantAdmin.AccessToken);
        (await EndStepAsync(first, dividend.DividendId, "propose-end", Reason)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var read = await RowVersionAsync(second, dividend.DividendId);

        (await dividend.ReceiveAsync(93.50m)).Status.ShouldBe(BankStatementLineStatus.Matched);

        (await Send(HttpMethod.Post, $"{Root}/{dividend.DividendId}/approve-end", second, new { rowVersion = read }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ShouldRefuseAsync(EndStepAsync(second, dividend.DividendId, "approve-end"), "No account waits for the payment of this dividend.");
        (await RunApplyAsync()).Posted.ShouldBe(2);
        var item = await ItemAsync(first, dividend.DividendId);
        (Text(item, "status"), Text(item, "end")).ShouldBe(("Applied", null));
    }

    /// <summary>R68, R70: a dividend from the feed with an accepted election. The election lapses, and money that comes later stays in
    /// suspense: nobody is owed it.</summary>
    [Test]
    public async Task MoneyThatComesAfterTheEnd_StaysInSuspense()
    {
        var dividend = await DividendWorld.CreateAsync(
            price: 25m, setUp: async (world, holders) =>
            {
                await SafekeepingHttp.EnsureActiveAsync(world.Tenant.Id, "USD");
                await DividendReinvestmentTests.ElectAsync(world, holders.Ned);
            });
        (await dividend.DividendAsync()).ElectionStatus.ShouldBe(ReinvestmentElectionStatus.Pending);
        await EndAsync(dividend.TenantAdmin, dividend.World.SecondTenantAdmin.AccessToken, dividend.DividendId, Reason);

        (await dividend.DividendAsync()).ElectionStatus.ShouldBe(ReinvestmentElectionStatus.Lapsed);
        var line = await dividend.ReceiveAsync(93.50m);

        (line.Status, line.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.DividendMismatch));
        (await ErrorsAsync(await StatementLineHttp.ActAsync(
                dividend.TenantAdmin, line.PublicId, "match", new() { ["corporateActionId"] = dividend.DividendId, ["note"] = "Checked" })))
            ["CorporateActionId"].ShouldBe(["Only a dividend that waits for its payment can take a receipt."]);
    }
}
