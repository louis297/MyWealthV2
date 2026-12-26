using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundChargeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R12 to R21, R38 and R40 (docs/features/fund-charges.md): the management fee and the expenses of a day are
/// accrued in the fund's day, are liabilities of its fund valuation and are in the unit price of that day.</summary>
[Parallelizable]
public class FundChargeAccrualTests : TestBase
{
    /// <summary>§1.1, from 03-01 to 04-01.</summary>
    [Test]
    public async Task TheDaysOfTheExample_HaveTheirRows_TheirLines_AndTheirPrices()
    {
        var (world, _) = await WithChargesAsync();

        await world.RunAsync(April(1));

        var accruals = await FundChargeDb.AccrualsAsync(world.FundId);
        accruals.Count.ShouldBe(64);
        accruals.ShouldAllBe(row => row.Complete);
        var fees = accruals.Where(row => row.Kind == FundChargeKind.ManagementFee).ToDictionary(row => row.Date);
        (fees.Keys.Min(), fees.Keys.Max(), fees.Count).ShouldBe((March(1), April(1), 32));
        new[] { March(1), March(2), March(3), March(6), March(31), April(1) }.Select(day => (fees[day].Base, fees[day].RatePercent, fees[day].Amount))
            .ShouldBe([
                (1_095_000m, 1m, 30.00000000m), (1_100_000m, 1m, 30.13698630m), (1_098_650m, 1m, 30.10000000m),
                (1_095_000m, 1m, 30.00000000m), (1_095_000m, 1m, 30.00000000m), (1_095_000m, 1m, 30.00000000m)]);
        fees.Values.Where(row => row.Date <= March(31)).Sum(row => row.Amount).ShouldBe(930.23698630m);
        accruals.Where(row => row.Kind == FundChargeKind.Expense)
            .ShouldAllBe(row => row.Amount == 20m && row.Base == null && row.RatePercent == null && row.ManagementFeeRateId == null);

        var valuations = (await FundValuationDb.StoredAsync(world.FundId)).ToDictionary(row => row.Date);
        var prices = (await FundUnitDb.PricesAsync(world.FundId)).ToDictionary(row => row.Date, row => row.Price);
        (DateOnly Day, decimal Assets, decimal Fee, decimal Expense, decimal NetAssetValue, decimal? Price)[] expected =
        [
            (March(1), 1_095_000.00m, 30.00m, 20.00m, 1_094_950.00m, 1.0933m),
            (March(2), 1_100_000.00m, 60.14m, 40.00m, 1_099_899.86m, 1.0982m),
            (March(3), 1_098_650.00m, 90.24m, 60.00m, 1_098_499.76m, 1.0968m),
            (March(6), 1_095_000.00m, 180.24m, 120.00m, 1_094_699.76m, null),
            (March(31), 1_095_000.00m, 930.24m, 620.00m, 1_093_449.76m, 1.0918m),
            (April(1), 1_095_000.00m, 960.24m, 640.00m, 1_093_399.76m, 1.0918m)
        ];
        foreach (var row in expected)
        {
            var valuation = valuations[row.Day];
            (valuation.Assets, Line(valuation, FundValuationLineKind.ManagementFeePayable), Line(valuation, FundValuationLineKind.ExpensePayable),
                    valuation.Liabilities, valuation.NetAssetValue, prices.GetValueOrDefault(row.Day))
                .ShouldBe((row.Assets, row.Fee, row.Expense, row.Fee + row.Expense, row.NetAssetValue, row.Price), row.Day.ToString("o"));
            fees[row.Day].FundValuationId.ShouldBe(valuation.Id);
        }

        // R21: a day before the first rate and the first day of the expense has no line, and its price is that of the assets.
        (valuations[new DateOnly(2021, 2, 26)].Lines.Count, prices[new DateOnly(2021, 2, 26)]).ShouldBe((1, 1.0934m));

        // R16: a second run finds nothing to do.
        await world.RunAsync(April(1));
        (await FundChargeDb.AccrualsAsync(world.FundId)).Count.ShouldBe(64);
    }

    private static decimal Line(FundValuation valuation, FundValuationLineKind kind) => valuation.Lines.Single(line => line.Kind == kind).Amount;

    /// <summary>R4, R12: a fund needs no unit to be charged. The rate of a day is the latest one that has started, and a rate of 0
    /// stops the fee, not what is owed.</summary>
    [Test]
    public async Task AFundWithNoUnit_IsAccrued_AtTheRateOfEachDay()
    {
        var world = await CreateAsync(unit: false);
        await FundChargeDb.AddRateAsync(world.FundId, March(5), 1m);
        await FundChargeDb.AddRateAsync(world.FundId, March(7), 0.73m);
        await FundChargeDb.AddRateAsync(world.FundId, March(8), 0m);

        await world.RunAsync(March(10));

        (await FundChargeDb.AccrualsAsync(world.FundId)).Select(row => (row.Date, row.RatePercent, row.Amount)).ShouldBe(
            [(March(5), 1m, 30m), (March(6), 1m, 30m), (March(7), 0.73m, 21.90m)]);
        (await FundValuationDb.StoredAsync(world.FundId)).Where(row => row.Date >= March(4)).Select(row => row.Liabilities)
            .ShouldBe([0m, 30m, 60m, 81.90m, 81.90m, 81.90m, 81.90m]);
    }

    /// <summary>R8, R10, R11: only an approved expense accrues, through its last day. What it accrued stays owed.</summary>
    [Test]
    public async Task AnExpense_AccruesFromItsFirstDayToItsLast_OnceItIsApproved()
    {
        var world = await CreateAsync(unit: false);
        await FundChargeDb.AddExpenseAsync(world.FundId, March(1), 100m, 3, "Audit fee");
        var stopped = await FundChargeDb.AddExpenseAsync(world.FundId, March(2), 60m, 6, "Registry fee");
        await FundChargeDb.AddExpenseAsync(world.FundId, March(1), 500m, 5, "Not approved", approved: false);
        await FundChargeDb.StopExpenseAsync(stopped, March(4));

        await world.RunAsync(March(6));

        (await FundChargeDb.AccrualsAsync(world.FundId)).Select(row => (row.Date, row.Amount)).ShouldBe([
            (March(1), 33.33333333m), (March(2), 33.33333333m), (March(2), 10m), (March(3), 33.33333333m), (March(3), 10m), (March(4), 10m)]);
        (await FundValuationDb.StoredAsync(world.FundId)).Where(row => row.Date >= March(1)).Select(row => row.Liabilities)
            .ShouldBe([33.33m, 76.67m, 120.00m, 130.00m, 130.00m, 130.00m]);
    }

    /// <summary>R17: the fee is accrued on what was counted, and stays as it is when the rate row that was missing arrives.</summary>
    [Test]
    public async Task AnIncompleteDay_IsAccruedOnWhatWasCounted_AndMarked()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FundValuationDb.AddAccountAsync(world.FundId, "USD", March(2), 3_500m);
        await world.RunAsync(March(2));

        var rows = (await FundChargeDb.AccrualsAsync(world.FundId)).Where(row => row.Date == March(2)).ToList();

        (await FundValuationDb.StoredAsync(world.FundId))[^1].Complete.ShouldBeFalse();
        rows.Select(row => (row.Kind, row.Base, row.Amount, row.Complete)).ShouldBe([
            (FundChargeKind.ManagementFee, 1_100_000m, 30.13698630m, false), (FundChargeKind.Expense, null, 20m, true)]);

        await Valuations.ValuationHttp.AddRateAsync("USD", "NZD", March(2), 1.6m);
        await world.RunAsync(March(3));

        var fees = await FundChargeDb.AccrualsAsync(world.FundId, FundChargeKind.ManagementFee);
        fees.Select(row => (row.Base, row.Complete)).ShouldBe([(1_095_000m, true), (1_100_000m, false), (1_104_250m, true)]);
    }

    /// <summary>R12, R20: the day whose price is held is accrued, the next one waits. A stated value is after the charges and
    /// changes no row.</summary>
    [Test]
    public async Task AStatedValue_ChangesNoRow_AndTheFundAccruesNothingWhileItWaits()
    {
        var (world, _) = await WithChargesAsync();
        await world.ChangeAsync(March(3), 100_000m);
        await world.RunAsync(March(5));
        (await FundChargeDb.AccrualsAsync(world.FundId)).Select(row => row.Date).LastOrDefault().ShouldBe(March(3));
        var path = $"{FundHttp.Path}/{world.FundId}/unit-prices/2021-03-03";
        async Task<string?> RowVersionAsync() => FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, path), "rowVersion");
        FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, path), "status").ShouldBe("Held");

        var stated = await TenantHttp.Send(
            HttpMethod.Post, $"{path}/stated-value", world.Admin,
            new { netAssetValue = 1_098_000m, reason = "One transfer was not the fund's.", rowVersion = await RowVersionAsync() });
        stated.StatusCode.ShouldBe(HttpStatusCode.NoContent, await stated.Content.ReadAsStringAsync());
        var approved = await TenantHttp.Send(
            HttpMethod.Post, $"{path}/stated-value/approve", world.Fund.SecondAdmin, new { rowVersion = await RowVersionAsync() });
        approved.StatusCode.ShouldBe(HttpStatusCode.NoContent, await approved.Content.ReadAsStringAsync());

        (await FundUnitDb.PricesAsync(world.FundId))[^1].Price.ShouldBe(1.0963m);
        (await FundChargeDb.AccrualsAsync(world.FundId, FundChargeKind.ManagementFee)).Select(row => (row.Date, row.Base)).ShouldBe(
            [(March(1), 1_095_000m), (March(2), 1_100_000m), (March(3), 1_198_650m)]);
    }

    /// <summary>R20: liabilities as large as the assets leave no price.</summary>
    [Test]
    public async Task AnExpenseLargerThanTheAssets_HoldsThePrice_WithNoValue()
    {
        var world = await CreateAsync();
        await FundChargeDb.AddExpenseAsync(world.FundId, March(1), 1_095_000m, 1);

        await world.RunAsync(March(1));

        var price = (await FundUnitDb.PricesAsync(world.FundId))[^1];
        (price.Date, price.Status, price.NetAssetValue).ShouldBe((March(1), UnitPriceStatus.Held, 0m));
        price.HoldReasons.HasFlag(UnitPriceHoldReasons.NoValue).ShouldBeTrue();
    }

    /// <summary>R40: the two lines come after the assets, on no account, with what was accrued and what was paid.</summary>
    [Test]
    public async Task TheFundValuationOfADay_ShowsWhatEachChargeOwes()
    {
        var (world, expense) = await WithChargesAsync();
        var audit = await FundChargeDb.AddExpenseAsync(world.FundId, March(2), 10m, 10, "Audit fee");
        await world.RunAsync(March(3));

        var lines = (await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/valuations/2021-03-02"))
            .GetProperty("lines").EnumerateArray().ToList();

        lines.Select(line => (FundHttp.Text(line, "kind"), FundHttp.Text(line, "side"), line.GetProperty("amount").GetDecimal(), line.GetProperty("value").GetDecimal()))
            .ShouldBe([
                ("Account", "Asset", 1_100_000m, 1_100_000m), ("ManagementFeePayable", "Liability", 60.14m, 60.14m),
                ("ExpensePayable", "Liability", 1m, 1m), ("ExpensePayable", "Liability", 40m, 40m)]);
        lines[1].EnumerateObject().Select(field => field.Name).ShouldBe(
            ["kind", "side", "accountId", "accountName", "currency", "amount", "status", "fx", "value", "accrued", "paid"]);
        (lines[1].GetProperty("accountId").ValueKind, lines[1].GetProperty("accountName").ValueKind, lines[1].GetProperty("fx").ValueKind)
            .ShouldBe((JsonValueKind.Null, JsonValueKind.Null, JsonValueKind.Null));
        (lines[1].GetProperty("accrued").GetDecimal(), lines[1].GetProperty("paid").GetDecimal(), FundHttp.Text(lines[1], "status"))
            .ShouldBe((60.13698630m, 0m, "Counted"));
        lines[2..].Select(line => (line.GetProperty("fundExpenseId").GetGuid(), FundHttp.Text(line, "fundExpenseName"), line.GetProperty("accrued").GetDecimal()))
            .ShouldBe([(audit, "Audit fee", 1m), (expense, "Supervisor fee, year to February 2028", 40m)]);
        lines[0].TryGetProperty("accrued", out _).ShouldBeFalse();
    }

    [Test]
    public async Task TheAccruals_AreReadNewestFirst_WithTheirFilters()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        var path = $"{FundHttp.Path}/{world.FundId}/fund-charge-accruals";
        (await FundChargeHttp.ItemsAsync(world.Admin, path)).ShouldBeEmpty();
        var audit = await FundChargeDb.AddExpenseAsync(world.FundId, March(2), 10m, 10, "Audit fee");
        await world.RunAsync(March(3));

        var fees = await FundChargeHttp.ItemsAsync(world.Admin, $"{path}?kind=ManagementFee&from=2021-03-01&to=2021-03-03");

        fees.Select(Row).ShouldBe([
            ("2021-03-03", "ManagementFee", null, 30.10000000m), ("2021-03-02", "ManagementFee", null, 30.13698630m),
            ("2021-03-01", "ManagementFee", null, 30.00000000m)]);
        fees[1].EnumerateObject().Select(field => field.Name).ShouldBe(
            ["date", "kind", "fundExpenseId", "fundExpenseName", "base", "ratePercent", "managementFeeRateId", "amount", "complete"]);
        (fees[1].GetProperty("base").GetDecimal(), fees[1].GetProperty("ratePercent").GetDecimal(), fees[1].GetProperty("complete").GetBoolean())
            .ShouldBe((1_100_000m, 1m, true));
        fees[1].GetProperty("managementFeeRateId").GetGuid().ShouldBe(
            (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId))).Single().GetProperty("id").GetGuid());

        var all = await FundChargeHttp.GetAsync(world.Fund.Officer, $"{path}?pageSize=4");
        all.GetProperty("totalCount").GetInt32().ShouldBe(8);
        var rows = all.GetProperty("items").EnumerateArray().ToList();
        rows.Select(Row).ShouldBe([
            ("2021-03-03", "ManagementFee", null, 30.10000000m), ("2021-03-03", "Expense", "Audit fee", 1m),
            ("2021-03-03", "Expense", "Supervisor fee, year to February 2028", 20m), ("2021-03-02", "ManagementFee", null, 30.13698630m)]);
        rows[1].GetProperty("fundExpenseId").GetGuid().ShouldBe(audit);
        new[] { "base", "ratePercent", "managementFeeRateId" }.ShouldAllBe(field => rows[1].GetProperty(field).ValueKind == JsonValueKind.Null);

        (await FundChargeHttp.ItemsAsync(world.Admin, $"{path}?fundExpenseId={expense}&to=2021-03-02")).Select(Row).ShouldBe([
            ("2021-03-02", "Expense", "Supervisor fee, year to February 2028", 20m), ("2021-03-01", "Expense", "Supervisor fee, year to February 2028", 20m)]);
        (await FundChargeHttp.ItemsAsync(world.Admin, $"{path}?complete=false")).ShouldBeEmpty();
        (await FundChargeHttp.ItemsAsync(world.Admin, $"{path}?complete=true&kind=expense&page=2&pageSize=3")).Count.ShouldBe(2);

        static (string?, string?, string?, decimal) Row(JsonElement row) =>
            (FundHttp.Text(row, "date"), FundHttp.Text(row, "kind"), FundHttp.Text(row, "fundExpenseName"), row.GetProperty("amount").GetDecimal());
    }

    [TestCase("?kind=Advisory", "Kind", "Kind must be ManagementFee or Expense.")]
    [TestCase("?from=2021-02-30", "From", "From must be a date as yyyy-MM-dd.")]
    [TestCase("?to=03/01/2021", "To", "To must be a date as yyyy-MM-dd.")]
    [TestCase("?from=2021-03-02&to=2021-03-01", "From", "From must not be after To.")]
    public async Task AFilterThatIsNotOne_Returns400AtItsField(string query, string field, string message)
    {
        var world = await FundWorld.CreateAsync("NZD");

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}/{world.FundId}/fund-charge-accruals{query}", world.Admin), field, message);
    }

    [Test]
    public async Task TheAccruals_AreReadByWhoReadsTheFund()
    {
        var world = await FundWorld.CreateAsync("NZD");
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var path = $"{FundHttp.Path}/{world.FundId}/fund-charge-accruals";

        foreach (var (token, expected) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Adviser, HttpStatusCode.Forbidden), (world.Customer, HttpStatusCode.Forbidden),
                     (world.Admin, HttpStatusCode.OK), (world.Officer, HttpStatusCode.OK), (world.System, HttpStatusCode.OK),
                     (other.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await TenantHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(expected);
        }

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={world.Tenant.PublicId}", world.Admin), "TenantId", "TenantId cannot be set.");
    }

    /// <summary>R40: the rate of today, on the item and in the list.</summary>
    [Test]
    public async Task TheFundItem_HasTheRateOfToday()
    {
        var world = await FundWorld.CreateAsync("NZD");
        await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, FundChargeHttp.Today.AddDays(1), 0.5m);
        (await FundHttp.GetAsync(world.Admin, world.FundId)).TryGetProperty("managementFee", out var none).ShouldBeTrue();
        none.ValueKind.ShouldBe(JsonValueKind.Null);
        await FundChargeDb.AddRateAsync(world.FundId, March(1), 1.25m);

        foreach (var item in new[]
                 {
                     await FundHttp.GetAsync(world.Admin, world.FundId), (await FundChargeHttp.ItemsAsync(world.Admin, FundHttp.Path)).Single()
                 })
        {
            var fee = item.GetProperty("managementFee");
            (fee.GetProperty("ratePercent").GetDecimal(), FundHttp.Text(fee, "effectiveFrom")).ShouldBe((1.25m, "2021-03-01"));
        }
    }
}
