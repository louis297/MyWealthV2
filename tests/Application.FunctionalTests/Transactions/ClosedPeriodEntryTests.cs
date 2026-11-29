using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>Period-close R13–R19: no hand entry on an External account is booked in the closed period (example 1).</summary>
[Parallelizable]
public class ClosedPeriodEntryTests : TestBase
{
    private const string ClosedThrough31March =
        "The period is closed through 2026-03-31 (UTC). bookedAt must be 2026-04-01T00:00:00Z or later.";

    [Test]
    public async Task Example1_ABuyDatedInTheClosedPeriod_Returns400_WithTheBodyOf82_AndWritesNothing()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var before = await TenantStateAsync(world.TenantId);
        var key = Guid.NewGuid();

        var response = await CustodialHttp.PostAsync(world.Token, Buy(world, "2026-03-06T01:00:00Z"), idempotencyKey: key);

        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.GetProperty("status").GetInt32().ShouldBe(400);
        json.RootElement.TryGetProperty("code", out _).ShouldBeFalse();
        var errors = json.RootElement.GetProperty("errors");
        errors.EnumerateObject().Select(property => property.Name).ShouldBe(["BookedAt"]);
        errors.GetProperty("BookedAt").EnumerateArray().Select(value => value.GetString()).ShouldBe([ClosedThrough31March]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        (await LedgerReplayHttp.LegCostAsync(world.H3)).ShouldBe(-400m);
        (await LedgerReplayHttp.LegCostAsync(world.H4)).ShouldBe(-200m);
    }

    [Test]
    public async Task Example1_TheLastSecondOfTheClosedPeriod_Returns400()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(world.Token, Buy(world, "2026-03-31T23:59:59Z"));

        (await PeriodCloseHttp.RefusalAsync(response, "BookedAt")).ShouldBe([ClosedThrough31March]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task Example1_AnInstantWithAnOffset_IsJudgedInUtc()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        // 1 April 12:30 in New Zealand is 31 March 23:30 UTC.
        var response = await CustodialHttp.PostAsync(world.Token, Buy(world, "2026-04-01T12:30:00+13:00"));

        (await PeriodCloseHttp.RefusalAsync(response, "BookedAt")).ShouldBe([ClosedThrough31March]);
    }

    [Test]
    public async Task Example1_TheFirstInstantOfTheOpenPeriod_Returns201_AndRestatesH4Only()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var entry = await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Buy(world, "2026-04-01T00:00:00Z")));

        entry.ShouldNotBe(Guid.Empty);
        (await LedgerReplayHttp.LegCostAsync(world.H3)).ShouldBe(-400m);
        (await LedgerReplayHttp.LegCostAsync(world.H4)).ShouldBe(-275m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((140m, 1925m));
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(3320m);
    }

    [Test]
    public async Task ATenantWithNoCloseDate_RefusesNothing()
    {
        var world = await Example1Async();

        await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Buy(world, "2026-03-06T01:00:00Z")));

        (await LedgerReplayHttp.LegCostAsync(world.H3)).ShouldBe(-520m);
    }

    [Test]
    public async Task ATransferAConversionAQuoteAndADividend_DatedInTheClosedPeriod_Return400()
    {
        var world = await Example1Async();
        var e2 = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "E2", "Bank", "USD");
        var nzd = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "E3", "Bank", "NZD");
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var before = await TenantStateAsync(world.TenantId);
        const string closed = "2026-03-25T01:00:00Z";

        foreach (var (path, body) in new (string, Dictionary<string, object?>)[]
                 {
                     (TransferPath, Transfer(world.AccountId, e2, 100m, closed)),
                     (FxPath, Conversion(world.AccountId, nzd, 100m, 165m, closed)),
                     (DividendPath, Dividend(world.AccountId, world.InstrumentId, 60m, 30m, closed))
                 })
        {
            var key = Guid.NewGuid();
            var response = await CustodialHttp.PostAsync(world.Token, body, path, key);

            (await PeriodCloseHttp.RefusalAsync(response, "BookedAt")).ShouldBe([ClosedThrough31March], path);
            (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse(path);
        }

        // The quote takes one amount (fx-conversions R20); on an External pair the closed period is refused first.
        var quote = await AccountHttp.Send(HttpMethod.Post, "/transactions/fx/quote", world.Token, new
        {
            fromAccountId = world.AccountId,
            toAccountId = nzd,
            sellAmount = 100m,
            bookedAt = closed
        });
        (await PeriodCloseHttp.RefusalAsync(quote, "BookedAt")).ShouldBe([ClosedThrough31March]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task ATransferAndADividend_InTheOpenPeriod_AreAccepted()
    {
        var world = await Example1Async();
        var e2 = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "E2", "Bank", "USD");
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Transfer(world.AccountId, e2, 100m, "2026-04-15T01:00:00Z"), TransferPath));
        await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Dividend(world.AccountId, world.InstrumentId, 40m, 30m, "2026-04-15T02:00:00Z"), DividendPath));
    }

    [Test]
    public async Task ASystemAdmin_GetsTheSame400()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var system = await AccountHttp.SignInSystemAdmin();
        var body = Buy(world, "2026-03-06T01:00:00Z");
        body["tenantId"] = world.TenantPublicId;

        var response = await CustodialHttp.PostAsync(system.AccessToken, body);

        (await PeriodCloseHttp.RefusalAsync(response, "BookedAt")).ShouldBe([ClosedThrough31March]);
    }

    [Test]
    public async Task AnAdviser_GetsTheSame400()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var ann = await FunctionalTestSetup.Oidc.SignInAsync("ann@north.example", "Password1!", "north-advisory");

        var response = await CustodialHttp.PostAsync(ann.AccessToken, Buy(world, "2026-03-06T01:00:00Z"));

        (await PeriodCloseHttp.RefusalAsync(response, "BookedAt")).ShouldBe([ClosedThrough31March]);
    }

    [Test]
    public async Task AnEntryAcceptedBeforeTheClose_ReplaysItsKeyAfterIt()
    {
        var world = await Example1Async();
        var key = Guid.NewGuid();
        var body = ValuationHttp.Cash(world.AccountId, "TransferIn", 50m, "2026-03-25T01:00:00Z");
        var first = await CreatedAsync(await CustodialHttp.PostAsync(world.Token, body, idempotencyKey: key));
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var replay = await CustodialHttp.PostAsync(world.Token, body, idempotencyKey: key);

        (await CreatedAsync(replay)).ShouldBe(first);
    }

    [Test]
    public async Task Example3_BetweenTheReopeningAndTheNewClose_20MarchIsAccepted_And27FebruaryIsRefused()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await PeriodCloseHttp.ReopenAsync(world.Token, "2026-02-28", "Sale of 20 March has the wrong quantity");

        var reverse = await CustodialHttp.ReverseAsync(world.Token, world.H3);
        await CreatedAsync(reverse);
        await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, ValuationHttp.Trade(world.AccountId, "Sell", world.InstrumentId, 30m, 15.00m, "2026-03-20T01:00:00Z")));
        var february = await CustodialHttp.PostAsync(
            world.Token, ValuationHttp.Cash(world.AccountId, "TransferIn", 10m, "2026-02-27T01:00:00Z"));
        (await PeriodCloseHttp.RefusalAsync(february, "BookedAt")).ShouldBe([
            "The period is closed through 2026-02-28 (UTC). bookedAt must be 2026-03-01T00:00:00Z or later."
        ]);

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        (await LedgerReplayHttp.LegCostAsync(world.H4)).ShouldBe(-200m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((50m, 500m));
    }

    /// <summary>Period-close example 1: E1 in USD with <c>TTT</c>; H1 to H4, H4 booked 14 April.</summary>
    private static async Task<Example1World> Example1Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "USD", price: null);
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(e1, "TransferIn", 5000m, "2026-03-02T01:00:00Z"));
        await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Buy", ttt, 100m, 10.00m, "2026-03-03T01:00:00Z"));
        var h3 = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Sell", ttt, 40m, 15.00m, "2026-03-20T01:00:00Z"));
        var h4 = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Sell", ttt, 20m, 16.00m, "2026-04-14T01:00:00Z"));
        return new Example1World(tenant.Id, tenant.PublicId, token, customer.PublicId, e1, ttt, h3, h4);
    }

    private static Dictionary<string, object?> Buy(Example1World world, string bookedAt) =>
        ValuationHttp.Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 16.00m, bookedAt);

    private sealed record Example1World(
        int TenantId,
        Guid TenantPublicId,
        string Token,
        Guid CustomerId,
        Guid AccountId,
        Guid InstrumentId,
        Guid H3,
        Guid H4);
}
