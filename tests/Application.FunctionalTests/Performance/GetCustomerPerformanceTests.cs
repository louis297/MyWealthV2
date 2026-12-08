using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceWorld;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Customer-performance R2, R4–R9, R18–R21, R23 and §8: the worked example of §1.1 on
/// <c>GET /users/customers/{id}/performance</c>, the period rules, the refusals and the statuses of a Customer.</summary>
[Parallelizable]
public class GetCustomerPerformanceTests : TestBase
{
    private static decimal? Decimal(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetDecimal();

    private static string? Text(JsonElement item, string name) => item.GetProperty(name).GetString();

    private static string[] Names(JsonElement item) => item.EnumerateObject().Select(property => property.Name).ToArray();

    private static decimal?[] Amounts(JsonElement item)
    {
        var amounts = item.GetProperty("amounts");
        return new[] { "moneyIn", "moneyOut", "withholdingTax", "advisoryFees", "tradeFees", "income", "foreignTax", "gain", "gainBeforeAdvisoryFees", "fees" }
            .Select(name => Decimal(amounts, name))
            .ToArray();
    }

    /// <summary>The four figures with their statuses: time-weighted (status, net, gross), money-weighted net and gross.</summary>
    private static (string?, decimal?, decimal?, string?, decimal?, string?, decimal?) Figures(JsonElement item)
    {
        var timeWeighted = item.GetProperty("timeWeighted");
        var moneyWeighted = item.GetProperty("moneyWeighted");
        var (net, gross) = (moneyWeighted.GetProperty("net"), moneyWeighted.GetProperty("gross"));
        return (
            Text(timeWeighted, "status"),
            Decimal(timeWeighted.GetProperty("net"), "returnPercent"),
            Decimal(timeWeighted.GetProperty("gross"), "returnPercent"),
            Text(net, "status"), Decimal(net, "returnPercent"),
            Text(gross, "status"), Decimal(gross, "returnPercent"));
    }

    private static (string?, bool, int, int, decimal?) TimeWeighted(JsonElement item)
    {
        var timeWeighted = item.GetProperty("timeWeighted");
        return (Text(timeWeighted, "status"), timeWeighted.GetProperty("approximate").GetBoolean(), timeWeighted.GetProperty("bridgedDays").GetInt32(),
            timeWeighted.GetProperty("noCapitalDays").GetInt32(), Decimal(timeWeighted, "unlinkedGain"));
    }

    private static JsonElement DayOf(JsonElement item, string date) =>
        item.GetProperty("days").EnumerateArray().Single(day => Text(day, "date") == date);

    [Test]
    public async Task TheWholeCustomer_IsTheBodyOfTheSpec()
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.Customer.PublicId);

        Names(item).ShouldBe(
        [
            "customerId", "currency", "status", "from", "to", "dayCount", "firstDay", "valuedThrough", "startValue", "endValue",
            "amounts", "timeWeighted", "moneyWeighted", "months", "accounts", "flows", "days"
        ]);
        (item.GetProperty("customerId").GetGuid(), Text(item, "currency"), Text(item, "status"), Text(item, "from"), Text(item, "to"),
                item.GetProperty("dayCount").GetInt32(), Text(item, "firstDay"), Text(item, "valuedThrough"), Decimal(item, "startValue"),
                Decimal(item, "endValue"))
            .ShouldBe((world.Customer.PublicId, "NZD", "Ok", "2026-06-15", "2026-07-05", 21, "2026-06-15", "2026-07-05", 0.00m, 59_961.58m));
        Amounts(item).ShouldBe([63_460.00m, 5_000.00m, 0.00m, 25.11m, 47.25m, 0.00m, 0.00m, 1_501.58m, 1_526.69m, 72.36m]);
        TimeWeighted(item).ShouldBe(("Ok", true, 2, 0, 0.00m));
        Figures(item).ShouldBe(("Ok", 2.4703m, 2.5136m, "Ok", 2.4664m, "Ok", 2.5078m));
        var annualised = new[] { item.GetProperty("timeWeighted").GetProperty("net"), item.GetProperty("timeWeighted").GetProperty("gross"),
            item.GetProperty("moneyWeighted").GetProperty("net"), item.GetProperty("moneyWeighted").GetProperty("gross") };
        annualised.Select(figure => Decimal(figure, "annualisedPercent")).ShouldAllBe(value => value == null);

        var accounts = item.GetProperty("accounts").EnumerateArray().ToList();
        accounts.Count.ShouldBe(2);
        Names(accounts[0]).ShouldBe(
            ["accountId", "currency", "from", "to", "dayCount", "startValue", "endValue", "amounts", "timeWeighted", "moneyWeighted"]);
        (accounts[0].GetProperty("accountId").GetGuid(), Text(accounts[0], "currency"), Text(accounts[0], "from"), Text(accounts[0], "to"),
                accounts[0].GetProperty("dayCount").GetInt32(), Decimal(accounts[0], "startValue"), Decimal(accounts[0], "endValue"))
            .ShouldBe((world.N1, "NZD", "2026-06-15", "2026-07-05", 21, 0.00m, 38_852.25m));
        Amounts(accounts[0]).ShouldBe([60_000.00m, 22_000.00m, 0.00m, 17.75m, 30.00m, 0.00m, 0.00m, 852.25m, 870.00m, 47.75m]);
        TimeWeighted(accounts[0]).ShouldBe(("Ok", false, 0, 0, 0.00m));
        Figures(accounts[0]).ShouldBe(("Ok", 2.0505m, 2.0975m, "Ok", 1.9005m, "Ok", 1.9401m));
        (accounts[1].GetProperty("accountId").GetGuid(), Text(accounts[1], "currency"), Text(accounts[1], "from"), Text(accounts[1], "to"),
                accounts[1].GetProperty("dayCount").GetInt32(), Decimal(accounts[1], "startValue"), Decimal(accounts[1], "endValue"))
            .ShouldBe((world.U1, "USD", "2026-06-18", "2026-07-05", 18, 0.00m, 12_145.76m));
        Amounts(accounts[1]).ShouldBe([11_860.00m, 0.00m, 0.00m, 4.24m, 10.00m, 0.00m, 0.00m, 285.76m, 290.00m, 14.24m]);
        TimeWeighted(accounts[1]).ShouldBe(("Ok", false, 0, 0, 0.00m));
        Figures(accounts[1]).ShouldBe(("Ok", 2.3919m, 2.4280m, "Ok", 2.5042m, "Ok", 2.5415m));

        var flows = item.GetProperty("flows").EnumerateArray().ToList();
        Names(flows[0]).ShouldBe(
            ["date", "transactionId", "accountId", "type", "effect", "currency", "amount", "value", "instrumentId", "quantity", "valuedFrom"]);
        flows.Select(flow => (Text(flow, "date"), flow.GetProperty("transactionId").GetGuid(), flow.GetProperty("accountId").GetGuid(),
                Text(flow, "type"), Text(flow, "effect"), Text(flow, "currency"), Decimal(flow, "amount"), Decimal(flow, "value"),
                Text(flow, "instrumentId"), Decimal(flow, "quantity"), Text(flow, "valuedFrom")))
            .ShouldBe(
            [
                ("2026-06-15", world.T["T1"], world.N1, "TransferIn", "Flow", "NZD", 60_000.00m, 60_000.00m, null, null, null),
                ("2026-06-18", world.T["T3"], world.N1, "FxConversion", "Internal", "NZD", -17_000.00m, -17_000.00m, null, null, null),
                ("2026-06-18", world.T["T3"], world.U1, "FxConversion", "Internal", "USD", 9_860.00m, 16_959.20m, null, null, null),
                ("2026-06-22", world.T["T5"], world.U1, "TransferIn", "Flow", "USD", 2_000.00m, 3_460.00m, null, null, null),
                ("2026-06-29", world.T["T6"], world.N1, "TransferOut", "Flow", "NZD", -5_000.00m, -5_000.00m, null, null, null),
                ("2026-07-02", world.T["T7"], world.N1, "Fee", "AdvisoryFee", "NZD", -17.75m, -17.75m, null, null, null),
                ("2026-07-02", world.T["T8"], world.U1, "Fee", "AdvisoryFee", "USD", -4.24m, -7.36m, null, null, null)
            ]);

        var days = item.GetProperty("days").EnumerateArray().ToList();
        days.Count.ShouldBe(21);
        Names(days[0]).ShouldBe(
        [
            "date", "value", "complete", "accounts", "incompleteAccounts", "missingAccounts", "currencies", "moneyIn", "moneyOut",
            "advisoryFee", "contributed", "status", "factor", "grossFactor", "index", "grossIndex"
        ]);
        // Performance-report R4: the three steps of §1.1.
        days.Select(day => Decimal(day, "contributed")).ShouldBe(
            Enumerable.Repeat<decimal?>(60_000.00m, 7)
                .Concat(Enumerable.Repeat<decimal?>(63_460.00m, 7))
                .Concat(Enumerable.Repeat<decimal?>(58_460.00m, 7)));

        // Performance-report R1–R3 and §8.1: the two months of §1.1, in the reporting currency.
        PerformanceMonths.Names(item).ShouldBe(PerformanceMonths.Fields);
        PerformanceMonths.Of(item).ShouldBe(
        [
            ("2026-06", "2026-06-15", "2026-06-30", 16, "2026-06-28", null, 63_460.00m, 5_000.00m, 0.00m, true,
                1.0493m, 1.0493m, 1.0493m, 1.0493m),
            ("2026-07", "2026-07-01", "2026-07-05", 5, "2026-07-05", 59_961.58m, 0.00m, 0.00m, 25.11m, true,
                1.4063m, 2.4703m, 1.4491m, 2.5136m)
        ]);
        AssertDay(DayOf(item, "2026-06-18"), 60_029.20m, true, "Daily", 0.00m, 0.00m, 0.00m, (0.9976599634m, 0.9976599634m, 1.0004866666m, 1.0004866666m),
            ("NZD", 43_070.00m, "Folded", null, null, 43_070.00m), ("USD", 9_860.00m, "Folded", 1.72m, "2026-06-18", 16_959.20m));
        AssertDay(DayOf(item, "2026-06-29"), 38_470.00m, false, "Incomplete", 0.00m, 5_000.00m, 0.00m, (null, null, null, null),
            ("NZD", 38_470.00m, "Folded", null, null, 38_470.00m), ("USD", 12_050.00m, "StaleRate", 1.732m, "2026-06-24", null));
        AssertDay(DayOf(item, "2026-07-01"), 59_824.00m, true, "Bridged", 0.00m, 0.00m, 0.00m, (1.0117362768m, 1.0117362768m, 1.0223519744m, 1.0223519744m),
            ("NZD", 38_770.00m, "Folded", null, null, 38_770.00m), ("USD", 12_100.00m, "Folded", 1.74m, "2026-07-01", 21_054.00m));
        AssertDay(DayOf(item, "2026-07-02"), 59_451.64m, true, "Daily", 0.00m, 0.00m, 25.11m, (0.9937757422m, 0.9941954734m, 1.0159885921m, 1.0164177052m),
            ("NZD", 38_552.25m, "Folded", null, null, 38_552.25m), ("USD", 12_045.76m, "Folded", 1.735m, "2026-07-02", 20_899.39m));
        (DayOf(item, "2026-06-15").GetProperty("accounts").GetInt32(), DayOf(item, "2026-06-17").GetProperty("accounts").GetInt32()).ShouldBe((1, 2));
        Decimal(DayOf(item, "2026-07-05"), "grossIndex").ShouldBe(1.0251359179m);
    }

    private static void AssertDay(
        JsonElement day,
        decimal value,
        bool complete,
        string status,
        decimal moneyIn,
        decimal moneyOut,
        decimal advisoryFee,
        (decimal?, decimal?, decimal?, decimal?) factors,
        params (string Currency, decimal Total, string Status, decimal? Rate, string? Date, decimal? Value)[] lines)
    {
        (Decimal(day, "value"), day.GetProperty("complete").GetBoolean(), day.GetProperty("accounts").GetInt32(),
                day.GetProperty("incompleteAccounts").GetInt32(), day.GetProperty("missingAccounts").GetInt32(), Text(day, "status"))
            .ShouldBe((value, complete, 2, 0, 0, status));
        (Decimal(day, "moneyIn"), Decimal(day, "moneyOut"), Decimal(day, "advisoryFee")).ShouldBe((moneyIn, moneyOut, advisoryFee));
        (Decimal(day, "factor"), Decimal(day, "grossFactor"), Decimal(day, "index"), Decimal(day, "grossIndex")).ShouldBe(factors);
        day.GetProperty("currencies").EnumerateArray().Select(line =>
            {
                var fx = line.GetProperty("fx");
                return (Text(line, "currency")!, line.GetProperty("total").GetDecimal(), Text(line, "status")!,
                    fx.ValueKind == JsonValueKind.Null ? null : (decimal?)fx.GetProperty("rate").GetDecimal(),
                    fx.ValueKind == JsonValueKind.Null ? null : Text(fx, "date"),
                    Decimal(line, "value"));
            })
            .ShouldBe(lines);
        foreach (var line in day.GetProperty("currencies").EnumerateArray().Where(line => line.GetProperty("fx").ValueKind != JsonValueKind.Null))
        {
            Text(line.GetProperty("fx"), "source").ShouldBe("Frankfurter");
        }
    }

    [TestCase("", "2026-06-15", "2026-07-05", 21, "Ok", 2.4703, 2.5136, "Ok", 2.4664, "Ok", 2.5078)]
    [TestCase("?to=2026-06-28", "2026-06-15", "2026-06-28", 14, "Ok", 1.0493, 1.0493, "Ok", 1.0542, "Ok", 1.0542)]
    [TestCase("?from=2026-07-02&to=2026-07-05", "2026-07-02", "2026-07-05", 4, "Ok", 0.2300, 0.2723, "Ok", 0.2300, "Ok", 0.2720)]
    [TestCase("?to=2026-06-29", "2026-06-15", "2026-06-29", 15, "ClosingIncomplete", null, null, "ClosingIncomplete", null, "ClosingIncomplete", null)]
    [TestCase("?from=2026-07-01", "2026-07-01", "2026-07-05", 5, "OpeningIncomplete", null, null, "OpeningIncomplete", null, "OpeningIncomplete", null)]
    public async Task EachPeriod_HasTheFiguresOfTheSpec(
        string query, string from, string to, int dayCount, string status, double? net, double? gross, string mwNetStatus, double? mwNet,
        string mwGrossStatus, double? mwGross)
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.Customer.PublicId, query);

        (Text(item, "status"), Text(item, "from"), Text(item, "to"), item.GetProperty("dayCount").GetInt32()).ShouldBe(("Ok", from, to, dayCount));
        Figures(item).ShouldBe((status, (decimal?)net, (decimal?)gross, mwNetStatus, (decimal?)mwNet, mwGrossStatus, (decimal?)mwGross));
        item.GetProperty("days").GetArrayLength().ShouldBe(dayCount);
    }

    [Test]
    public async Task APeriodFromAnIncompleteOpeningDay_HasNoFigure_AndItsAccountsHaveTheirs()
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.Customer.PublicId, "?from=2026-07-01");

        (Decimal(item, "startValue"), Decimal(item, "endValue")).ShouldBe((null, 59_961.58m));
        TimeWeighted(item).ShouldBe(("OpeningIncomplete", false, 0, 0, null));
        var accounts = item.GetProperty("accounts").EnumerateArray().ToList();
        accounts.Select(account => (Text(account, "from"), Text(account.GetProperty("timeWeighted"), "status"))).ShouldBe(
            [("2026-07-01", "Ok"), ("2026-07-01", "Ok")]);
        accounts.Select(account => Decimal(account, "startValue")).ShouldBe([38_670.00m, 12_025.00m]);
    }

    [Test]
    public async Task AFromBeforeTheFirstDay_IsReadAsTheFirstDay()
    {
        var world = await CreateAsync();

        var item = await ReadPerformanceAsync(world.Token, world.Customer.PublicId, "?from=2026-06-01&to=2026-06-28");

        (Text(item, "from"), item.GetProperty("dayCount").GetInt32(), Decimal(item.GetProperty("timeWeighted").GetProperty("net"), "returnPercent"))
            .ShouldBe(("2026-06-15", 14, 1.0493m));
    }

    [TestCase("?from=2026-13-01", "From")]
    [TestCase("?to=yesterday", "To")]
    [TestCase("?to=2026-07-06", "To", "A return can be read only up to the last day the Customer is valued for.")]
    [TestCase("?to=2026-06-14", "To", "A return can be read only from the first day the Customer is valued for.")]
    [TestCase("?from=2026-07-03&to=2026-07-02", "From", "From must not be after To.")]
    public async Task ARefusedPeriod_Is400(string query, string field, string? message = null)
    {
        var world = await CreateAsync();

        var response = await PerformanceAsync(world.Token, world.Customer.PublicId, query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        var errors = await CustodialHttp.ErrorsAsync(response);
        errors.Keys.ShouldBe([field]);
        if (message is not null)
        {
            errors[field].ShouldBe([message]);
        }
    }

    [Test]
    public async Task APeriodOfMoreThan3660Days_Is400()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var account = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", new DateOnly(2016, 6, 1));
        await StoreAsync(account, [new Day(new DateOnly(2016, 6, 1), 100.00m), new Day(Jun(20), 100.00m)]);

        var response = await PerformanceAsync(tokens.AccessToken, customer.PublicId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response))["From"].ShouldBe(["A period covers at most 3,660 days."]);
    }

    [Test]
    public async Task ACustomerWithExternalAccountsOnly_AlsoWithStoredClosedDays_HasNoCustodialAccount()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var external = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Bank", "Bank", "NZD");
        await StoreDaysAsync(external, Jun(15), Jun(17), 999.00m);

        var item = await ReadPerformanceAsync(tokens.AccessToken, customer.PublicId, "?from=2026-06-15");

        AssertNoFigure(item, customer.PublicId, "NoCustodialAccount");
    }

    [Test]
    public async Task ACustomerWhoseCustodialAccountIsNotValuedYet_IsNotValued()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));

        var item = await ReadPerformanceAsync(tokens.AccessToken, customer.PublicId, "?to=2026-06-17");

        AssertNoFigure(item, customer.PublicId, "NotValued");
    }

    private static void AssertNoFigure(JsonElement item, Guid customerId, string status)
    {
        (item.GetProperty("customerId").GetGuid(), Text(item, "currency"), Text(item, "status")).ShouldBe((customerId, "NZD", status));
        foreach (var name in new[] { "from", "to", "dayCount", "firstDay", "valuedThrough", "startValue", "endValue", "amounts", "timeWeighted", "moneyWeighted" })
        {
            item.GetProperty(name).ValueKind.ShouldBe(JsonValueKind.Null, name);
        }

        (item.GetProperty("months").GetArrayLength(), item.GetProperty("accounts").GetArrayLength(), item.GetProperty("flows").GetArrayLength(),
                item.GetProperty("days").GetArrayLength())
            .ShouldBe((0, 0, 0, 0));
    }

    [Test]
    public async Task TheReportingCurrency_ChangedBetweenTwoReads_ChangesTheFiguresAndTheCurrency()
    {
        var world = await CreateAsync();
        await AddRateAsync("NZD", "USD", Jul(4), 0.5750m);
        await AddRateAsync("NZD", "USD", Jul(5), 0.5750m);

        var inNzd = await ReadPerformanceAsync(world.Token, world.Customer.PublicId, "?from=2026-07-05");
        await SetReportingCurrencyAsync(world.Tenant.Id, "USD");
        var inUsd = await ReadPerformanceAsync(world.Token, world.Customer.PublicId, "?from=2026-07-05");

        (Text(inNzd, "currency"), Decimal(inNzd, "startValue"), Decimal(inNzd, "endValue")).ShouldBe(("NZD", 59_961.58m, 59_961.58m));
        // 12,145.76 USD and 38,852.25 NZD at 0.5750: 22,340.04.
        (Text(inUsd, "currency"), Decimal(inUsd, "startValue"), Decimal(inUsd, "endValue")).ShouldBe(("USD", 34_485.80m, 34_485.80m));
        DayOf(inUsd, "2026-07-05").GetProperty("currencies").EnumerateArray().Select(line => (Text(line, "currency"), Text(line, "status")))
            .ShouldBe([("NZD", "Folded"), ("USD", "Folded")]);
        // The account's own figures are in its own currency, read as before.
        inUsd.GetProperty("accounts")[0].GetProperty("endValue").GetDecimal().ShouldBe(38_852.25m);
    }
}
