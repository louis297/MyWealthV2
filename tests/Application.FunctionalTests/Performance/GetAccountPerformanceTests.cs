using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceWorld;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Account-performance R2–R5, R24–R26 and §8: the worked example of §1.1 on <c>GET /accounts/{id}/performance</c>,
/// the period rules, the refusals and the two statuses of an account.</summary>
[Parallelizable]
public class GetAccountPerformanceTests : TestBase
{
    private static decimal? Decimal(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetDecimal();

    private static string? Text(JsonElement item, string name) => item.GetProperty(name).GetString();

    private static (string?, decimal?, decimal?, string?, decimal?, decimal?, string?, decimal?, decimal?, string?, decimal?, decimal?) Figures(JsonElement item)
    {
        var timeWeighted = item.GetProperty("timeWeighted");
        var moneyWeighted = item.GetProperty("moneyWeighted");
        var (net, gross) = (moneyWeighted.GetProperty("net"), moneyWeighted.GetProperty("gross"));
        return (
            Text(timeWeighted, "status"),
            Decimal(timeWeighted.GetProperty("net"), "returnPercent"),
            Decimal(timeWeighted.GetProperty("gross"), "returnPercent"),
            Text(net, "status"), Decimal(net, "returnPercent"), Decimal(net, "annualisedPercent"),
            Text(gross, "status"), Decimal(gross, "returnPercent"), Decimal(gross, "annualisedPercent"),
            Text(item, "from"), Decimal(timeWeighted.GetProperty("net"), "annualisedPercent"), Decimal(item, "startValue"));
    }

    [Test]
    public async Task TheWholeAccount_IsTheBodyOfTheSpec()
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.AccountId);

        item.EnumerateObject().Select(property => property.Name).ShouldBe(
        [
            "accountId", "currency", "status", "from", "to", "dayCount", "firstDay", "valuedThrough", "startValue", "endValue",
            "amounts", "timeWeighted", "moneyWeighted", "months", "flows", "days"
        ]);
        (item.GetProperty("accountId").GetGuid(), Text(item, "currency"), Text(item, "status"), Text(item, "from"), Text(item, "to"),
            item.GetProperty("dayCount").GetInt32(), Text(item, "firstDay"), Text(item, "valuedThrough"), Decimal(item, "startValue"),
            Decimal(item, "endValue"))
            .ShouldBe((world.AccountId, "NZD", "Ok", "2026-04-03", "2026-05-05", 33, "2026-04-01", "2026-05-05", 0.00m, 120_369.80m));

        var amounts = item.GetProperty("amounts");
        new[] { "moneyIn", "moneyOut", "withholdingTax", "advisoryFees", "tradeFees", "income", "foreignTax", "gain", "gainBeforeAdvisoryFees", "fees" }
            .Select(name => Decimal(amounts, name))
            .ShouldBe([130_500.00m, 15_132.00m, 132.00m, 66.20m, 150.00m, 400.00m, 0.00m, 5_001.80m, 5_068.00m, 216.20m]);

        var timeWeighted = item.GetProperty("timeWeighted");
        (Text(timeWeighted, "status"), timeWeighted.GetProperty("approximate").GetBoolean(), timeWeighted.GetProperty("bridgedDays").GetInt32(),
            timeWeighted.GetProperty("noCapitalDays").GetInt32(), Decimal(timeWeighted, "unlinkedGain"))
            .ShouldBe(("Ok", true, 3, 0, 0.00m));
        Figures(item).ShouldBe(("Ok", 4.3945m, 4.4521m, "Ok", 4.3206m, null, "Ok", 4.3780m, null, "2026-04-03", null, 0.00m));
        Decimal(timeWeighted.GetProperty("gross"), "annualisedPercent").ShouldBeNull();

        item.GetProperty("flows").EnumerateArray().Select(flow => (
                Text(flow, "date"), flow.GetProperty("transactionId").GetGuid(), Text(flow, "type"), Text(flow, "effect"), Decimal(flow, "amount"),
                Text(flow, "valuedFrom")))
            .ShouldBe(
            [
                ("2026-04-03", world.T["T1"], "TransferIn", "Flow", 100_000.00m, null),
                ("2026-04-08", world.T["T3"], "TransferIn", "Flow", 5_000.00m, null),
                ("2026-04-09", world.T["T4"], "Reversal", "Flow", -5_000.00m, null),
                ("2026-04-10", world.T["T5"], "StockIn", "Flow", 25_500.00m, "StoredValuation"),
                ("2026-04-20", world.T["T6"], "TransferOut", "Flow", -10_000.00m, null),
                ("2026-04-23", world.T["T7"], "Dividend", "WithholdingTax", -132.00m, null),
                ("2026-05-02", world.T["T8"], "Fee", "AdvisoryFee", -66.20m, null)
            ]);
        var stockIn = item.GetProperty("flows")[3];
        (stockIn.GetProperty("instrumentId").GetGuid(), Decimal(stockIn, "quantity")).ShouldBe((world.Bbb, 100m));
        item.GetProperty("flows")[0].GetProperty("instrumentId").ValueKind.ShouldBe(JsonValueKind.Null);

        PerformanceMonths.Of(item).ShouldBe(
        [
            ("2026-04", "2026-04-03", "2026-04-30", 28, "2026-04-30", 119_560.00m, 130_500.00m, 15_132.00m, 0.00m, true,
                3.6922m, 3.6922m, 3.6922m, 3.6922m),
            ("2026-05", "2026-05-01", "2026-05-05", 5, "2026-05-05", 120_369.80m, 0.00m, 0.00m, 66.20m, false,
                0.6773m, 4.3945m, 0.7329m, 4.4521m)
        ]);
        PerformanceMonths.Names(item).ShouldBe(PerformanceMonths.Fields);

        var days = item.GetProperty("days").EnumerateArray().ToList();
        days.Count.ShouldBe(33);
        days.Select(day => Text(day, "date")).First().ShouldBe("2026-04-03");
        days[0].EnumerateObject().Select(property => property.Name).ShouldBe(
        [
            "date", "value", "complete", "moneyIn", "moneyOut", "advisoryFee", "contributed", "status", "factor", "grossFactor", "index",
            "grossIndex"
        ]);
        var shown = days.Where(day => Text(day, "date") is "2026-04-20" or "2026-04-21" or "2026-05-02")
            .Select(day => (Text(day, "date"), Decimal(day, "value"), day.GetProperty("complete").GetBoolean(), Decimal(day, "moneyIn"),
                Decimal(day, "moneyOut"), Decimal(day, "advisoryFee"), Decimal(day, "contributed"), Text(day, "status"), Decimal(day, "factor"),
                Decimal(day, "grossFactor"), Decimal(day, "index"), Decimal(day, "grossIndex")))
            .ToList();
        shown.ShouldBe(
        [
            ("2026-04-20", 92_250.00m, false, 0.00m, 10_000.00m, 0.00m, 115_500.00m, "Incomplete", null, null, null, null),
            ("2026-04-21", 117_478.00m, true, 0.00m, 0.00m, 0.00m, 115_500.00m, "Bridged", 0.9955074796m, 0.9955074796m, 1.0177252277m,
                1.0177252277m),
            ("2026-05-02", 119_866.80m, true, 0.00m, 0.00m, 66.20m, 115_368.00m, "Daily", 0.9994480251m, 1.0000000000m, 1.0395823786m,
                1.0401565189m)
        ]);
        // On the last day the value less the contributed value is the gain (performance-report R4).
        (Decimal(days[^1], "value") - Decimal(days[^1], "contributed")).ShouldBe(5_001.80m);
        Decimal(days[^1], "grossIndex").ShouldBe(1.0445213532m);
    }

    [Test]
    public async Task TheFivePeriodsOfTheWorkedExample()
    {
        var world = await CreateAsync();

        Figures(await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-01&to=2026-05-05"))
            .ShouldBe(("Ok", 4.3945m, 4.4521m, "Ok", 4.3206m, null, "Ok", 4.3780m, null, "2026-04-03", null, 0.00m));
        var april = await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-06&to=2026-04-30");
        Figures(april).ShouldBe(("Ok", 3.6922m, 3.6922m, "Ok", 3.5595m, null, "Ok", 3.5595m, null, "2026-04-06", null, 100_000.00m));
        (april.GetProperty("dayCount").GetInt32(), april.GetProperty("timeWeighted").GetProperty("approximate").GetBoolean()).ShouldBe((25, true));
        Figures(await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-05-01&to=2026-05-05"))
            .ShouldBe(("Ok", 0.6773m, 0.7329m, "Ok", 0.6773m, null, "Ok", 0.7329m, null, "2026-05-01", null, 119_560.00m));
        Figures(await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-01&to=2026-04-19"))
            .ShouldBe(("ClosingIncomplete", null, null, "ClosingIncomplete", null, null, "ClosingIncomplete", null, null, "2026-04-03", null, 0.00m));
        var opening = await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-21&to=2026-05-05");
        Figures(opening)
            .ShouldBe(("OpeningIncomplete", null, null, "OpeningIncomplete", null, null, "OpeningIncomplete", null, null, "2026-04-21", null, null));
        (Text(opening, "status"), opening.GetProperty("dayCount").GetInt32(), Decimal(opening, "endValue"),
            Decimal(opening.GetProperty("timeWeighted"), "unlinkedGain"), opening.GetProperty("timeWeighted").GetProperty("approximate").GetBoolean())
            .ShouldBe(("Ok", 15, 120_369.80m, null, false));
    }

    [Test]
    public async Task TheDates_DefaultToTheFirstFundedDayAndToValuedThrough_AndAFromBeforeTheFirstDayIsTheFirstDay()
    {
        var world = await CreateAsync();

        var toOnly = await ReadPerformanceAsync(world.Token, world.AccountId, "?to=2026-04-30");
        (Text(toOnly, "from"), Text(toOnly, "to")).ShouldBe(("2026-04-03", "2026-04-30"));
        var fromOnly = await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-06");
        (Text(fromOnly, "from"), Text(fromOnly, "to"), fromOnly.GetProperty("dayCount").GetInt32()).ShouldBe(("2026-04-06", "2026-05-05", 30));
        var early = await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2025-01-01&to=2026-04-07");
        (Text(early, "from"), Text(early, "firstDay")).ShouldBe(("2026-04-03", "2026-04-01"));
    }

    [Test]
    public async Task AFromOnADayWithNothingInvested_MovesToTheFirstMoneyIn()
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.AccountId, "?from=2026-04-02&to=2026-04-07");

        (Text(item, "from"), item.GetProperty("dayCount").GetInt32(), Decimal(item, "startValue")).ShouldBe(("2026-04-03", 5, 0.00m));
        Decimal(item.GetProperty("timeWeighted").GetProperty("net"), "returnPercent").ShouldBe(0.8500m);
    }

    [TestCase("?from=yesterday", "From")]
    [TestCase("?to=2026-13-01", "To")]
    [TestCase("?to=2026-05-06", "To")]
    [TestCase("?to=2026-03-31", "To")]
    [TestCase("?from=2026-04-10&to=2026-04-09", "From")]
    public async Task ARefusedPeriod_Is400(string query, string field)
    {
        var world = await CreateAsync();

        var response = await PerformanceAsync(world.Token, world.AccountId, query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldBe([field]);
    }

    [Test]
    public async Task ToAfterValuedThrough_SaysWhy()
    {
        var world = await CreateAsync();

        var response = await PerformanceAsync(world.Token, world.AccountId, "?to=2026-05-06");

        (await CustodialHttp.ErrorsAsync(response))["To"]
            .ShouldBe(["A return can be read only up to the last day the account is valued for."]);
    }

    [Test]
    public async Task APeriodOfMoreThan3660Days_Is400()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var accountId = await CustodialHttp.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "Managed", "NZD");
        await StoreAsync(accountId, [new Day(new DateOnly(2016, 1, 1), 0.00m), new Day(new DateOnly(2026, 1, 9), 0.00m)]);

        var response = await PerformanceAsync(tokens.AccessToken, accountId, "?to=2026-01-09");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response))["From"].ShouldBe(["A period covers at most 3,660 days."]);
        (await PerformanceAsync(tokens.AccessToken, accountId, "?from=2016-01-10&to=2026-01-09")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AnExternalAccount_IsNotCustodial_AlsoWithStoredClosedDays()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var plain = await CustodialHttp.OpenExternalAsync(tokens.AccessToken, customer.PublicId, "Held elsewhere", currency: "NZD");
        var closed = await CustodialHttp.OpenExternalAsync(tokens.AccessToken, customer.PublicId, "Closed days", currency: "NZD");
        await StoreAsync(closed, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), 1_000.00m);

        foreach (var accountId in new[] { plain, closed })
        {
            var item = await ReadPerformanceAsync(tokens.AccessToken, accountId, "?from=2026-03-01");

            ShouldHaveNoFigure(item, accountId, "NotCustodial");
        }
    }

    [Test]
    public async Task ACustodialAccountWithNoStoredValuation_IsNotValued_WhateverTheDates()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var accountId = await CustodialHttp.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "Managed", "NZD");

        ShouldHaveNoFigure(await ReadPerformanceAsync(tokens.AccessToken, accountId), accountId, "NotValued");
        ShouldHaveNoFigure(await ReadPerformanceAsync(tokens.AccessToken, accountId, "?from=2026-01-01&to=2030-01-05"), accountId, "NotValued");
    }

    [Test]
    public async Task AClosedAccount_AnswersForTheDaysItWasValued()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var accountId = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Closed", "Brokerage", "NZD");
        await PostAsync(tokens.AccessToken, Cash(accountId, "TransferIn", 1_000.00m, Iso(new DateOnly(2026, 3, 2), 9)));
        await PostAsync(tokens.AccessToken, Cash(accountId, "CloseOut", -1_000.00m, Iso(new DateOnly(2026, 3, 4), 9)));
        await ValuationRunDb.MakeCustodialAsync(accountId, At(new DateOnly(2026, 3, 1), 1));
        await TaxYearHttp.CloseAccountAsync(accountId);
        await StoreAsync(accountId,
        [
            new Day(new DateOnly(2026, 3, 1), 0.00m), new Day(new DateOnly(2026, 3, 2), 1_000.00m),
            new Day(new DateOnly(2026, 3, 3), 1_000.00m), new Day(new DateOnly(2026, 3, 4), 0.00m)
        ]);

        var item = await ReadPerformanceAsync(tokens.AccessToken, accountId);

        (Text(item, "status"), Text(item, "from"), Text(item, "to"), Text(item, "valuedThrough"),
            Decimal(item.GetProperty("timeWeighted").GetProperty("net"), "returnPercent"), Decimal(item.GetProperty("amounts"), "moneyOut"))
            .ShouldBe(("Ok", "2026-03-02", "2026-03-04", "2026-03-04", 0.0000m, 1_000.00m));
    }

    private static void ShouldHaveNoFigure(JsonElement item, Guid accountId, string status)
    {
        (item.GetProperty("accountId").GetGuid(), Text(item, "currency"), Text(item, "status")).ShouldBe((accountId, "NZD", status));
        foreach (var name in new[]
                 {
                     "from", "to", "dayCount", "firstDay", "valuedThrough", "startValue", "endValue", "amounts", "timeWeighted", "moneyWeighted"
                 })
        {
            item.GetProperty(name).ValueKind.ShouldBe(JsonValueKind.Null, name);
        }

        item.GetProperty("months").GetArrayLength().ShouldBe(0);
        item.GetProperty("flows").GetArrayLength().ShouldBe(0);
        item.GetProperty("days").GetArrayLength().ShouldBe(0);
    }
}
