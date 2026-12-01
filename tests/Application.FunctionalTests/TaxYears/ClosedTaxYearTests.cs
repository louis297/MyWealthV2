using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.TaxYears.TaxYearHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.TaxYears;

/// <summary>
/// Closed-tax-year R3–R6 and example 2 through the API: a Customer of the Tenant holds <c>TTT</c>, classified
/// <c>Attributing</c> for tax year 2026, on an External account, and the TenantAdmin closes and reopens the ledger.
/// </summary>
[Parallelizable]
public class ClosedTaxYearTests : TestBase
{
    [Test]
    public async Task Example2_Rows1245_ClosedAndClosedThrough_FollowEachChangeOfTheCloseDate()
    {
        var world = await WorldAsync();

        // Row 1: no close date.
        await ShouldBeMarkedAsync(world, 2026, false, null);

        // Row 2: closed through 31 March.
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await ShouldBeMarkedAsync(world, 2026, true, "2026-03-31");

        // Row 4: reopened to 28 February, with a note.
        await PeriodCloseHttp.ReopenAsync(world.Token, "2026-02-28");
        await ShouldBeMarkedAsync(world, 2026, false, "2026-02-28");

        // Row 5: closed through 31 March again.
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await ShouldBeMarkedAsync(world, 2026, true, "2026-03-31");
    }

    [Test]
    public async Task TheTwoFields_StandBetweenLedgerReadAtAndHoldings()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var year = await ReadAsync(world.Token, world.Customer.PublicId, 2026);

        var names = year.EnumerateObject().Select(property => property.Name).ToList();
        names.IndexOf("closed").ShouldBe(names.IndexOf("ledgerReadAt") + 1);
        names.IndexOf("closedThrough").ShouldBe(names.IndexOf("ledgerReadAt") + 2);
        names.IndexOf("holdings").ShouldBe(names.IndexOf("ledgerReadAt") + 3);
        year.GetProperty("closed").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task TheCustomer_ReadsBothFields_ForThemselves()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);

        var year = await ReadAsync(customer.AccessToken, world.Customer.PublicId, 2026);

        Mark(year).ShouldBe((true, "2026-03-31"));
    }

    [Test]
    public async Task ACloseDateOf30March_LeavesTaxYear2026NotClosed_AndClosesTaxYear2025()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-30");

        await ShouldBeMarkedAsync(world, 2026, false, "2026-03-30");
        await ShouldBeMarkedAsync(world, 2025, true, "2026-03-30");
    }

    [Test]
    public async Task EveryOtherField_IsEqual_BeforeAndAfterAClose()
    {
        var world = await WorldAsync();
        var before = await ReadAsync(world.Token, world.Customer.PublicId, 2026);

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var after = await ReadAsync(world.Token, world.Customer.PublicId, 2026);

        Mark(after).ShouldBe((true, "2026-03-31"));
        WithoutMark(after).ShouldBe(WithoutMark(before));
    }

    [Test]
    public async Task TwoTenants_ACloseOfOneTenant_LeavesTheOthersReadOpen_AndTheOtherTenantsCustomerIdIs404()
    {
        var north = await WorldAsync();
        var south = await WorldAsync("South Advisory", "south-advisory", "south.example");

        await PeriodCloseHttp.CloseAsync(north.Token, "2026-03-31");

        await ShouldBeMarkedAsync(north, 2026, true, "2026-03-31");
        await ShouldBeMarkedAsync(south, 2026, false, null);
        (await Send(south.Token, north.Customer.PublicId, "2026")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(north.Token, south.Customer.PublicId, "2026")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AfterAClose_AnEntryDatedInMarch_IsRefused_AndTheReadAnswersTheSameEvents()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var before = await ReadAsync(world.Token, world.Customer.PublicId, 2026);

        var response = await CustodialHttp.PostAsync(
            world.Token, Trade(world.Account, "Buy", world.Ttt, 50m, 11.00m, "2026-03-20T01:00:00Z"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        var after = await ReadAsync(world.Token, world.Customer.PublicId, 2026);
        Mark(after).ShouldBe((true, "2026-03-31"));
        WithoutMark(after).ShouldBe(WithoutMark(before));
    }

    [Test]
    public async Task AnEntryCommittedBeforeTheClose_IsInTheReadThatSaysClosed()
    {
        var world = await WorldAsync();
        var sale = await PostAsync(world.Token, Trade(world.Account, "Sell", world.Ttt, 40m, 12.00m, "2026-03-20T01:00:00Z"));

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var year = await ReadAsync(world.Token, world.Customer.PublicId, 2026);

        Mark(year).ShouldBe((true, "2026-03-31"));
        var events = HoldingOf(year, "TTT").GetProperty("events").EnumerateArray().ToList();
        events.Select(e => e.GetProperty("transactionId").GetGuid()).ShouldContain(sale);
        HoldingOf(year, "TTT").GetProperty("closing").GetProperty("quantity").GetDecimal().ShouldBe(60m);
    }

    private sealed record World(User Customer, string Token, Guid Account, Guid Ttt);

    /// <summary>
    /// A Customer with one External NZD account holding 100 <c>TTT</c>, bought on 10 February 2026, with its prices of
    /// 31 March 2025 and 2026.
    /// </summary>
    [Test]
    public async Task R12_AClosedTaxYear_KeepsItsClosingValueAndItsAmounts_AfterALatePriceAndRate_AndATenantThatHasNotClosedTakesThem()
    {
        // Closed-day-market-data R12: T1 closes through 31 March 2026; T2 does not close.
        var t1 = await MarketWorldAsync();
        var t2 = await MarketWorldAsync("South Advisory", "south-advisory", "south.example");
        await AddRateAsync("USD", "NZD", new DateOnly(2026, 3, 9), 1.7000m, new DateTimeOffset(2026, 3, 10, 11, 30, 0, TimeSpan.Zero));
        await AddRateAsync("USD", "NZD", new DateOnly(2026, 3, 31), 1.7100m, new DateTimeOffset(2026, 4, 1, 11, 30, 0, TimeSpan.Zero));
        await PeriodCloseHttp.CloseAsync(t1.Token, "2026-03-31");

        var before = await ReadAsync(t1.Token, t1.Customer.PublicId, 2026);
        Figures(before).ShouldBe((1_778.40m, 1_700.00m));
        Figures(await ReadAsync(t2.Token, t2.Customer.PublicId, 2026)).ShouldBe((1_778.40m, 1_700.00m));

        // A price row of 31 March and a rate row of the date of the acquisition, stored after the close.
        await AddPriceAsync(t1.Ttt, "USD", new DateOnly(2026, 3, 31), 11.00m);
        await AddPriceAsync(t2.Ttt, "USD", new DateOnly(2026, 3, 31), 11.00m);
        await AddRateAsync("USD", "NZD", new DateOnly(2026, 3, 10), 1.8000m);

        var after = await ReadAsync(t1.Token, t1.Customer.PublicId, 2026);
        Figures(after).ShouldBe((1_778.40m, 1_700.00m));
        WithoutMark(after).ShouldBe(WithoutMark(before));
        Figures(await ReadAsync(t2.Token, t2.Customer.PublicId, 2026)).ShouldBe((1_881.00m, 1_800.00m));
    }

    /// <summary>The closing value of <c>TTT</c> and the NZD amount of its acquisition of 10 March.</summary>
    private static (decimal Closing, decimal Acquisition) Figures(JsonElement year)
    {
        var holding = HoldingOf(year, "TTT");
        var acquisition = holding.GetProperty("events").EnumerateArray().Single(e => e.GetProperty("kind").GetString() == "Acquisition");
        return (holding.GetProperty("closing").GetProperty("value").GetDecimal(), acquisition.GetProperty("amount").GetDecimal());
    }

    /// <summary>
    /// Closed-day-market-data R12: a Customer with an External USD account that buys 100 <c>TTT</c>, quoted in USD and
    /// <c>Attributing</c> for 2026, at 10.00 on 10 March 2026. The bar of 30 March is stored before any close; 31 March
    /// has none.
    /// </summary>
    private static async Task<World> MarketWorldAsync(
        string tenantName = "North Advisory", string tenantCode = "north-advisory", string domain = "north.example")
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin(
            tenantName, tenantCode, $"tess@{domain}", adviserEmail: $"ann@{domain}", customerEmail: $"ned@{domain}");
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "USD", price: null);
        await ClassifyAsync(token, ttt, "AU", 2026, "Attributing");
        await PostAsync(token, Cash(account, "TransferIn", 5_000.00m, "2026-01-05T00:00:00Z"));
        await PostAsync(token, Trade(account, "Buy", ttt, 100m, 10.00m, "2026-03-10T01:00:00Z"));
        await AddPriceAsync(ttt, "USD", new DateOnly(2026, 3, 30), 10.40m, new DateTimeOffset(2026, 3, 31, 12, 0, 0, TimeSpan.Zero));
        return new World(customer, token, account, ttt);
    }

    private static async Task<World> WorldAsync(
        string tenantName = "North Advisory", string tenantCode = "north-advisory", string domain = "north.example")
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin(
            tenantName, tenantCode, $"tess@{domain}", adviserEmail: $"ann@{domain}", customerEmail: $"ned@{domain}");
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "NZD");
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "NZD", price: null);
        await ClassifyAsync(token, ttt, "AU", 2026, "Attributing");
        await PostAsync(token, Cash(account, "TransferIn", 5_000.00m, "2026-01-05T00:00:00Z"));
        await PostAsync(token, Trade(account, "Buy", ttt, 100m, 10.00m, "2026-02-10T01:00:00Z"));
        await AddPriceAsync(ttt, "NZD", new DateOnly(2025, 3, 31), 9.50m);
        await AddPriceAsync(ttt, "NZD", new DateOnly(2026, 3, 31), 12.00m);
        return new World(customer, token, account, ttt);
    }

    private static async Task ShouldBeMarkedAsync(World world, int taxYear, bool closed, string? closedThrough) =>
        Mark(await ReadAsync(world.Token, world.Customer.PublicId, taxYear)).ShouldBe((closed, closedThrough));

    private static (bool Closed, string? ClosedThrough) Mark(JsonElement year)
    {
        var closedThrough = year.GetProperty("closedThrough");
        return (year.GetProperty("closed").GetBoolean(),
            closedThrough.ValueKind == JsonValueKind.Null ? null : closedThrough.GetString());
    }

    /// <summary>The item without <c>ledgerReadAt</c>, <c>closed</c> and <c>closedThrough</c>.</summary>
    private static string WithoutMark(JsonElement year)
    {
        var node = JsonNode.Parse(year.GetRawText())!.AsObject();
        node.Remove("ledgerReadAt");
        node.Remove("closed");
        node.Remove("closedThrough");
        return node.ToJsonString();
    }
}
