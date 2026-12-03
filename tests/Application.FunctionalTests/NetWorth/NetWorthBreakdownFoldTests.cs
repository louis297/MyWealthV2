using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>The fold of the net-worth breakdowns (docs/features/net-worth-breakdown-fold.md): <c>folded</c> on each
/// entry of <c>byCustomer</c>, <c>byAccountType</c> and <c>byCustodyMode</c> and on each item of <c>topHoldings</c>,
/// with one rate row per currency for the whole read; <c>topHoldings</c> ranked by that value and cut to 10.</summary>
[Parallelizable]
public class NetWorthBreakdownFoldTests : TestBase
{
    private const string BookedAt = "2026-03-02T09:00:00Z";

    [Test]
    public async Task Example1_FoldsEachEntry_WithTheRatesOfTheRead_AndKeepsTheEntriesAsTheyWere()
    {
        var world = await SeedExample1Async();

        var netWorth = await ValuationRunHttp.GetAsync(world.Admin.AccessToken, "/net-worth");

        var top = netWorth.Folded();
        top.GetProperty("total").GetDecimal().ShouldBe(6_432.00m);
        top.GetProperty("complete").GetBoolean().ShouldBeFalse();
        var topLines = top.GetProperty("currencies").EnumerateArray().ToList();
        FoldAssert.Line(topLines[0], "JPY", 1_200_000m, "StaleRate", (0.0105m, Today.AddDays(-5)), null);
        FoldAssert.Line(topLines[1], "NZD", 4_700.00m, "Folded", null, 4_700.00m);
        FoldAssert.Line(topLines[2], "USD", 1_000.00m, "Folded", (1.732m, Today), 1_732.00m);

        var breakdowns = netWorth.GetProperty("breakdowns");
        var byCustodyMode = Entries(breakdowns, "byCustodyMode");
        byCustodyMode.Select(entry => entry.GetProperty("custodyMode").GetString()).ShouldBe(["Custodial", "External"]);
        byCustodyMode[0].EnumerateObject().Select(property => property.Name).ShouldBe(["custodyMode", "currencies", "folded"]);
        var custodial = AssertEntry(byCustodyMode[0], 2_200.00m, complete: true, lines: 1);
        FoldAssert.Line(custodial[0], "NZD", 2_200.00m, "Folded", null, 2_200.00m);
        var external = AssertEntry(byCustodyMode[1], 4_232.00m, complete: false, lines: 3);
        FoldAssert.Line(external[0], "JPY", 1_200_000m, "StaleRate", (0.0105m, Today.AddDays(-5)), null);
        FoldAssert.Line(external[1], "NZD", 2_500.00m, "Folded", null, 2_500.00m);
        FoldAssert.Line(external[2], "USD", 1_000.00m, "Folded", (1.732m, Today), 1_732.00m);

        var byCustomer = Entries(breakdowns, "byCustomer");
        byCustomer.Select(entry => entry.GetProperty("name").GetString()).ShouldBe(["Customer A", "Customer B"]);
        byCustomer[0].EnumerateObject().Select(property => property.Name).ShouldBe(["customerId", "name", "currencies", "folded"]);
        Nets(byCustomer[0]).ShouldBe([("NZD", 2_200.00m), ("USD", 1_000.00m)]);
        Nets(byCustomer[1]).ShouldBe([("JPY", 1_200_000m), ("NZD", 2_500.00m)]);
        var customerA = AssertEntry(byCustomer[0], 3_932.00m, complete: true, lines: 2);
        FoldAssert.Line(customerA[0], "NZD", 2_200.00m, "Folded", null, 2_200.00m);
        FoldAssert.Line(customerA[1], "USD", 1_000.00m, "Folded", (1.732m, Today), 1_732.00m);
        var customerB = AssertEntry(byCustomer[1], 2_500.00m, complete: false, lines: 2);
        FoldAssert.Line(customerB[0], "JPY", 1_200_000m, "StaleRate", (0.0105m, Today.AddDays(-5)), null);
        FoldAssert.Line(customerB[1], "NZD", 2_500.00m, "Folded", null, 2_500.00m);

        var byAccountType = Entries(breakdowns, "byAccountType");
        byAccountType.Select(entry => entry.GetProperty("type").GetString()).ShouldBe(["Bank", "Brokerage"]);
        byAccountType[0].EnumerateObject().Select(property => property.Name).ShouldBe(["type", "currencies", "folded"]);
        var bank = AssertEntry(byAccountType[0], 2_500.00m, complete: true, lines: 1);
        FoldAssert.Line(bank[0], "NZD", 2_500.00m, "Folded", null, 2_500.00m);
        var brokerage = AssertEntry(byAccountType[1], 3_932.00m, complete: false, lines: 3);
        FoldAssert.Line(brokerage[0], "JPY", 1_200_000m, "StaleRate", (0.0105m, Today.AddDays(-5)), null);
        FoldAssert.Line(brokerage[1], "NZD", 2_200.00m, "Folded", null, 2_200.00m);
        FoldAssert.Line(brokerage[2], "USD", 1_000.00m, "Folded", (1.732m, Today), 1_732.00m);

        AssertOneRatePerCurrency(netWorth);
        AssertTheEntriesAddUp(netWorth);
    }

    [Test]
    public async Task AnEntryWhoseOnlyCurrencyHasNoRate_HasTotalZero_AndIsIncomplete()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var gbp = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Pounds", "Bank", "GBP");
        await PostAsync(tokens.AccessToken, Cash(gbp, "TransferIn", 50.00m, BookedAt));

        var breakdowns = (await ValuationRunHttp.GetAsync(tokens.AccessToken, "/net-worth")).GetProperty("breakdowns");

        foreach (var name in new[] { "byCustomer", "byAccountType", "byCustodyMode" })
        {
            var lines = AssertEntry(Entries(breakdowns, name).Single(), 0m, complete: false, lines: 1);
            FoldAssert.Line(lines[0], "GBP", 50.00m, "NoRate", null, null);
        }
    }

    [Test]
    public async Task Example2_EachEntryIsRoundedOnItsOwn_AndNothingIsAdjusted()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var custodial = await CustodialHttp.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "Managed", "USD");
        var external = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Held elsewhere", "Bank", "USD");
        (await CustodialHttp.FundAsync(tokens.AccessToken, custodial, 100.25m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await PostAsync(tokens.AccessToken, Cash(external, "TransferIn", 50.10m, BookedAt));
        await AddRateAsync("USD", "NZD", Today, 1.7310m);

        var netWorth = await ValuationRunHttp.GetAsync(tokens.AccessToken, "/net-worth");

        netWorth.Folded().GetProperty("total").GetDecimal().ShouldBe(260.26m);
        var byCustodyMode = Entries(netWorth.GetProperty("breakdowns"), "byCustodyMode");
        FoldAssert.Line(AssertEntry(byCustodyMode[0], 173.53m, complete: true, lines: 1)[0], "USD", 100.25m, "Folded", (1.731m, Today), 173.53m);
        FoldAssert.Line(AssertEntry(byCustodyMode[1], 86.72m, complete: true, lines: 1)[0], "USD", 50.10m, "Folded", (1.731m, Today), 86.72m);
        AssertEntry(Entries(netWorth.GetProperty("breakdowns"), "byCustomer").Single(), 260.26m, complete: true, lines: 1);
    }

    [Test]
    public async Task Example1_FoldsEachHolding_AndRanksThemByTheirValueInTheReportingCurrency()
    {
        var world = await SeedExample1Async();

        var netWorth = await ValuationRunHttp.GetAsync(world.Admin.AccessToken, "/net-worth");

        var top = Entries(netWorth.GetProperty("breakdowns"), "topHoldings");
        top.Select(item => item.GetProperty("symbol").GetString()).ShouldBe(["UUU", "AAA", "NNN", "JJJ"]);
        top[0].EnumerateObject().Select(property => property.Name).ShouldBe([
            "instrumentId", "symbol", "quantity", "marketValue", "currency", "folded"
        ]);
        top[0].GetProperty("folded").EnumerateObject().Select(property => property.Name).ShouldBe(["status", "fx", "value"]);
        AssertHolding(top[0], world.Uuu, 20m, 800.00m, "USD");
        FoldAssert.Rated(top[0].GetProperty("folded"), "Folded", (1.732m, Today), 1_385.60m);
        AssertHolding(top[1], world.Aaa, 100m, 1_200.00m, "NZD");
        FoldAssert.Rated(top[1].GetProperty("folded"), "Folded", null, 1_200.00m);
        AssertHolding(top[2], world.Nnn, 10m, 0m, "USD");
        FoldAssert.Rated(top[2].GetProperty("folded"), "Folded", (1.732m, Today), 0.00m);
        AssertHolding(top[3], world.Jjj, 1_000m, 1_200_000m, "JPY");
        FoldAssert.Rated(top[3].GetProperty("folded"), "StaleRate", (0.0105m, Today.AddDays(-5)), null);

        AssertOneRatePerCurrency(netWorth);
    }

    [Test]
    public async Task AHoldingWithNoPrice_HasValueZeroWhenItsCurrencyIsFolded_AndNoValueWhenItIsNot()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var pounds = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Pounds", "Brokerage", "GBP");
        var kiwi = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Kiwi", "Brokerage", "NZD");
        var unpricedGbp = await CustodialHttp.CreateInstrumentAsync(tokens.AccessToken, "GGG", "GBP", price: null);
        var unpricedNzd = await CustodialHttp.CreateInstrumentAsync(tokens.AccessToken, "KKK", "NZD", price: null);
        await PostAsync(tokens.AccessToken, Opening(pounds, BookedAt, (unpricedGbp, 5m, 1m)));
        await PostAsync(tokens.AccessToken, Opening(kiwi, BookedAt, (unpricedNzd, 7m, 1m)));

        var netWorth = await ValuationRunHttp.GetAsync(tokens.AccessToken, "/net-worth");

        var top = Entries(netWorth.GetProperty("breakdowns"), "topHoldings");
        top.Count.ShouldBe(2);
        AssertHolding(top[0], unpricedNzd, 7m, 0m, "NZD");
        FoldAssert.Rated(top[0].GetProperty("folded"), "Folded", null, 0.00m);
        AssertHolding(top[1], unpricedGbp, 5m, 0m, "GBP");
        FoldAssert.Rated(top[1].GetProperty("folded"), "NoRate", null, null);
    }

    [Test]
    public async Task TwelvePricedHoldings_GiveTheTenOfLargestValue()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var account = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Broker", "Brokerage", "NZD");
        var legs = new List<(Guid, decimal, decimal)>();
        for (var index = 1; index <= 12; index++)
        {
            legs.Add((await CustodialHttp.CreateInstrumentAsync(tokens.AccessToken, $"S{index:00}", "NZD", index * 10m), 1m, 1m));
        }

        await PostAsync(tokens.AccessToken, Opening(account, BookedAt, [.. legs]));

        var netWorth = await ValuationRunHttp.GetAsync(tokens.AccessToken, "/net-worth");

        Entries(netWorth.GetProperty("breakdowns"), "topHoldings").Select(item => item.GetProperty("symbol").GetString())
            .ShouldBe(["S12", "S11", "S10", "S09", "S08", "S07", "S06", "S05", "S04", "S03"]);
    }

    [Test]
    public async Task BothRoutesAndEveryScope_FoldTheSame_AndNoOtherCustomerOrTenantIsIn()
    {
        var world = await SeedExample1Async(customerBHasAnotherAdviser: true);

        var customerRoute = await ValuationRunHttp.GetAsync(
            world.Admin.AccessToken, $"/users/customers/{world.CustomerA.PublicId}/net-worth");
        var breakdowns = customerRoute.GetProperty("breakdowns");
        var entry = Entries(breakdowns, "byCustomer").Single();
        entry.GetProperty("customerId").GetGuid().ShouldBe(world.CustomerA.PublicId);
        var lines = AssertEntry(entry, 3_932.00m, complete: true, lines: 2);
        FoldAssert.Line(lines[0], "NZD", 2_200.00m, "Folded", null, 2_200.00m);
        FoldAssert.Line(lines[1], "USD", 1_000.00m, "Folded", (1.732m, Today), 1_732.00m);
        var top = Entries(breakdowns, "topHoldings");
        top.Select(item => item.GetProperty("symbol").GetString()).ShouldBe(["UUU", "AAA", "NNN"]);
        FoldAssert.Rated(top[0].GetProperty("folded"), "Folded", (1.732m, Today), 1_385.60m);

        var customerA = await TestApp.IssueAccessTokenAsync(world.CustomerA);
        var own = await ValuationRunHttp.GetAsync(customerA.AccessToken, "/net-worth");
        own.GetProperty("breakdowns").GetRawText().ShouldBe(breakdowns.GetRawText());
        own.Folded().GetRawText().ShouldBe(customerRoute.Folded().GetRawText());

        var adviser = await TestApp.IssueAccessTokenAsync(world.Adviser);
        var assigned = (await ValuationRunHttp.GetAsync(adviser.AccessToken, "/net-worth")).GetProperty("breakdowns");
        Entries(assigned, "byCustomer").Select(row => row.GetProperty("name").GetString()).ShouldBe(["Customer A"]);
        Entries(assigned, "topHoldings").Select(item => item.GetProperty("symbol").GetString()).ShouldBe(["UUU", "AAA", "NNN"]);

        var (south, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Co", "south-co", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await SetReportingCurrencyAsync(south.Id, "USD");
        var southBroker = await AccountHttp.OpenAccountAsync(southTokens.AccessToken, southCustomer.PublicId, "South broker", "Brokerage", "NZD");
        var sss = await CustodialHttp.CreateInstrumentAsync(southTokens.AccessToken, "SSS", "NZD", 10.00m);
        await PostAsync(southTokens.AccessToken, Opening(southBroker, BookedAt, (sss, 10m, 1m)));
        await AddRateAsync("NZD", "USD", Today, 0.6m);

        var southRead = await ValuationRunHttp.GetAsync(southTokens.AccessToken, "/net-worth");
        var southEntry = Entries(southRead.GetProperty("breakdowns"), "byCustomer").Single();
        southEntry.GetProperty("customerId").GetGuid().ShouldBe(southCustomer.PublicId);
        southEntry.GetProperty("folded").GetProperty("currency").GetString().ShouldBe("USD");
        southEntry.GetProperty("folded").GetProperty("total").GetDecimal().ShouldBe(60.00m);
        var southHolding = Entries(southRead.GetProperty("breakdowns"), "topHoldings").Single();
        southHolding.GetProperty("instrumentId").GetGuid().ShouldBe(sss);
        FoldAssert.Rated(southHolding.GetProperty("folded"), "Folded", (0.6m, Today), 60.00m);

        var north = (await ValuationRunHttp.GetAsync(world.Admin.AccessToken, "/net-worth")).GetProperty("breakdowns");
        Entries(north, "byCustomer").Select(row => row.GetProperty("name").GetString()).ShouldBe(["Customer A", "Customer B"]);
        Entries(north, "topHoldings").Select(item => item.GetProperty("instrumentId").GetGuid()).ShouldNotContain(sss);
        (await AccountHttp.Send(
            HttpMethod.Get, $"/users/customers/{southCustomer.PublicId}/net-worth", world.Admin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>Example 1 of §1.1: Customer A with A1 (Custodial, NZD) and A2 (External, USD), Customer B with B1
    /// (External Bank, NZD) and B2 (External, JPY); a fresh USD rate and a JPY rate five days old.</summary>
    /// <param name="customerBHasAnotherAdviser">Customer B is assigned to a second Adviser, so the first one has
    /// Customer A alone.</param>
    private static async Task<Example1> SeedExample1Async(bool customerBHasAnotherAdviser = false)
    {
        var (tenant, adviser, _, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var adviserOfB = customerBHasAnotherAdviser
            ? await TestApp.CreatePersonAsync(UserRole.Adviser, "Blair", "blair@north.example", "Password1!", tenant.Id)
            : adviser;
        var a = await TestApp.CreatePersonAsync(UserRole.Customer, "Customer A", "a@north.example", "Password1!", tenant.Id, adviser.Id);
        var b = await TestApp.CreatePersonAsync(UserRole.Customer, "Customer B", "b@north.example", "Password1!", tenant.Id, adviserOfB.Id);

        var a1 = await CustodialHttp.OpenCustodialAsync(token, a.PublicId, "A1", "NZD");
        var a2 = await AccountHttp.OpenAccountAsync(token, a.PublicId, "A2", "Brokerage", "USD");
        var b1 = await AccountHttp.OpenAccountAsync(token, b.PublicId, "B1", "Bank", "NZD");
        var b2 = await AccountHttp.OpenAccountAsync(token, b.PublicId, "B2", "Brokerage", "JPY");

        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", 12.00m);
        var uuu = await CustodialHttp.CreateInstrumentAsync(token, "UUU", "USD", 40.00m);
        var nnn = await CustodialHttp.CreateInstrumentAsync(token, "NNN", "USD", price: null);
        var jjj = await CustodialHttp.CreateInstrumentAsync(token, "JJJ", "JPY", 1_200m);

        (await CustodialHttp.FundAsync(token, a1, 2_200.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await CustodialHttp.InsertManualTradeAsync(a1, "Buy", aaa, 100m, price: 12.00m);
        await PostAsync(token, Cash(a2, "TransferIn", 200.00m, BookedAt));
        await PostAsync(token, Opening(a2, BookedAt, (uuu, 20m, 1m), (nnn, 10m, 1m)));
        await PostAsync(token, Cash(b1, "TransferIn", 2_500.00m, BookedAt));
        await PostAsync(token, Opening(b2, BookedAt, (jjj, 1_000m, 1m)));

        await AddRateAsync("USD", "NZD", Today, 1.7320m);
        await AddRateAsync("JPY", "NZD", Today.AddDays(-5), 0.0105m);
        return new Example1(tenant, adviser, tokens, a, b, aaa, uuu, nnn, jjj);
    }

    private static List<JsonElement> Entries(JsonElement breakdowns, string name) =>
        breakdowns.GetProperty(name).EnumerateArray().ToList();

    private static List<(string?, decimal)> Nets(JsonElement entry) =>
        entry.GetProperty("currencies").EnumerateArray()
            .Select(row => (row.GetProperty("currency").GetString(), row.GetProperty("net").GetDecimal()))
            .ToList();

    /// <summary>Asserts the <c>folded</c> of an entry (R4) and answers its lines.</summary>
    private static List<JsonElement> AssertEntry(JsonElement entry, decimal total, bool complete, int lines)
    {
        var folded = entry.GetProperty("folded");
        folded.ValueKind.ShouldBe(JsonValueKind.Object);
        folded.EnumerateObject().Select(property => property.Name).ShouldBe(["currency", "total", "complete", "currencies"]);
        folded.GetProperty("currency").GetString().ShouldBe("NZD");
        folded.GetProperty("total").GetDecimal().ShouldBe(total);
        folded.GetProperty("complete").GetBoolean().ShouldBe(complete);
        var rows = folded.GetProperty("currencies").EnumerateArray().ToList();
        rows.Count.ShouldBe(lines);
        return rows;
    }

    /// <summary>R3: a currency has one <c>status</c> and one <c>fx</c> in every fold of the response: the top level,
    /// each entry and each holding quoted in it.</summary>
    private static void AssertOneRatePerCurrency(JsonElement netWorth)
    {
        var expected = netWorth.Folded().GetProperty("currencies").EnumerateArray()
            .ToDictionary(line => line.GetProperty("currency").GetString()!, Rate);
        var breakdowns = netWorth.GetProperty("breakdowns");
        foreach (var line in new[] { "byCustomer", "byAccountType", "byCustodyMode" }
                     .SelectMany(name => Entries(breakdowns, name))
                     .SelectMany(entry => entry.GetProperty("folded").GetProperty("currencies").EnumerateArray()))
        {
            Rate(line).ShouldBe(expected[line.GetProperty("currency").GetString()!]);
        }

        foreach (var holding in Entries(breakdowns, "topHoldings"))
        {
            Rate(holding.GetProperty("folded")).ShouldBe(expected[holding.GetProperty("currency").GetString()!]);
        }
    }

    private static void AssertHolding(JsonElement item, Guid instrumentId, decimal quantity, decimal marketValue, string currency)
    {
        item.GetProperty("instrumentId").GetGuid().ShouldBe(instrumentId);
        item.GetProperty("quantity").GetDecimal().ShouldBe(quantity);
        item.GetProperty("marketValue").GetDecimal().ShouldBe(marketValue);
        item.GetProperty("currency").GetString().ShouldBe(currency);
    }

    private static async Task SetReportingCurrencyAsync(int tenantId, string currency)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Tenants] SET [ReportingCurrency] = {currency} WHERE [Id] = {tenantId}");
    }

    private static string Rate(JsonElement line) =>
        line.GetProperty("status").GetString() + " " + line.GetProperty("fx").GetRawText();

    /// <summary>R7: in each breakdown the totals of the entries add up to the top-level total (exactly, in example 1),
    /// and the top level is complete exactly when every entry is.</summary>
    private static void AssertTheEntriesAddUp(JsonElement netWorth)
    {
        var top = netWorth.Folded();
        var breakdowns = netWorth.GetProperty("breakdowns");
        foreach (var name in new[] { "byCustomer", "byAccountType", "byCustodyMode" })
        {
            var folds = Entries(breakdowns, name).Select(entry => entry.GetProperty("folded")).ToList();
            folds.Sum(fold => fold.GetProperty("total").GetDecimal()).ShouldBe(top.GetProperty("total").GetDecimal());
            folds.All(fold => fold.GetProperty("complete").GetBoolean()).ShouldBe(top.GetProperty("complete").GetBoolean());
        }
    }

    private sealed record Example1(
        Tenant Tenant,
        User Adviser,
        TokenResponse Admin,
        User CustomerA,
        User CustomerB,
        Guid Aaa,
        Guid Uuu,
        Guid Nnn,
        Guid Jjj);
}
