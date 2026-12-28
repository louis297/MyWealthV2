using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R9 to R20 and R41 to R43 (docs/features/fund-pricing-errors.md): a draft is worked out as it is
/// written, changed as a whole and deleted, and what the reads say of it.</summary>
[Parallelizable]
public class PricingErrorRecordTests : TestBase
{
    /// <summary>A fund whose Tuesday and Wednesday are priced at 1.0000 with 1,000,000 units, and nobody dealt.</summary>
    private static async Task<FundUnitWorld> QuietAsync()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.RunAsync(2);
        return world;
    }

    [Test]
    public async Task TheExample_IsRecorded_WithEveryFigureOfIt()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var response = await PostAsync(world.Admin, world.FundId, ExampleBody());

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(Path(world.FundId, id));
        var item = await ItemAsync(world.Fund.Officer, world.FundId, id);
        Fields(item).ShouldBe([
            "id", "managedFundId", "status", "settled", "cause", "noticeText", "foundOn", "firstDay", "lastDay", "dayCount", "largestErrorPercent",
            "reachesThreshold", "currency", "dealCount", "days", "totals", "firmPayment", "proposal", "approvedBy", "approvedAt", "enteredBy",
            "enteredAt", "appliedDay", "appliedAt", "correctedOn", "preventionSteps", "allowed", "rowVersion"
        ]);
        (item.GetProperty("id").GetGuid(), item.GetProperty("managedFundId").GetGuid(), FundHttp.Text(item, "status"), Flag(item, "settled"))
            .ShouldBe((id, world.FundId, "Draft", false));
        (FundHttp.Text(item, "cause"), FundHttp.Text(item, "noticeText"), FundHttp.Text(item, "firstDay"), FundHttp.Text(item, "lastDay"))
            .ShouldBe((Cause, NoticeText, "2021-06-08", "2021-06-09"));
        (Number(item, "dayCount"), Number(item, "largestErrorPercent"), Flag(item, "reachesThreshold"), FundHttp.Text(item, "currency"), Number(item, "dealCount"))
            .ShouldBe((2m, 0.49m, true, "NZD", 5m));
        FundHttp.Text(item.GetProperty("enteredBy"), "name").ShouldBe("Tess Admin");
        item.GetProperty("enteredAt").GetDateTimeOffset().ShouldBeGreaterThan(before);
        foreach (var field in new[] { "proposal", "approvedBy", "approvedAt", "appliedDay", "appliedAt", "correctedOn", "preventionSteps" })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        item.GetProperty("allowed").EnumerateArray().Select(step => step.GetString()).ShouldBe(["Change", "Delete", "Propose"]);
        var days = item.GetProperty("days").EnumerateArray().ToList();
        Fields(days[0]).ShouldBe([
            "date", "publishedPrice", "basis", "pricedNetAssetValue", "unitsOnIssue", "priceDecimals", "correctNetAssetValue", "correctPrice",
            "errorPercent", "thresholdPercent", "reachesThreshold", "overstatement", "managementFeeExcess", "dealCount"
        ]);
        days.Select(day => (
                FundHttp.Text(day, "date"), Number(day, "publishedPrice"), Number(day, "pricedNetAssetValue"), Number(day, "unitsOnIssue"),
                Number(day, "correctNetAssetValue"), Number(day, "correctPrice"), Number(day, "errorPercent")))
            .ShouldBe([
                ("2021-06-08", 1.1059m, 1_107_560.00m, 1_001_508.1781m, 1_102_160.00m, 1.1005m, 0.49m),
                ("2021-06-09", 1.1078m, 1_126_950.00m, 1_017_305.7184m, 1_121_550.00m, 1.1025m, 0.48m)
            ]);
        days.Select(day => (
                FundHttp.Text(day, "basis"), Number(day, "thresholdPercent"), Flag(day, "reachesThreshold"), Number(day, "overstatement"),
                Number(day, "managementFeeExcess"), Number(day, "dealCount")))
            .ShouldBe([
                ("NetAssetValue", 0.30m, true, 5_400.00m, 0.14794521m, 3m), ("NetAssetValue", 0.30m, true, 5_400.00m, 0.14794521m, 2m)
            ]);
        item.GetProperty("totals").EnumerateObject().Select(field => (field.Name, Value: Number(item.GetProperty("totals"), field.Name))).ShouldBe([
            ("disadvantagedCount", 3m), ("advantagedCount", 2m), ("unaffectedCount", 0m), ("belowMinimumCount", 1m), ("compensation", 112.31m),
            ("belowMinimumAmount", 2.39m), ("unitsIssued", null), ("amountPaid", null), ("amountOutsidePlatform", null), ("fundLoss", 239.00m),
            ("managementFeeExcess", 0.29589042m), ("minimumCompensationAmount", 5.00m)
        ]);
        var payment = item.GetProperty("firmPayment");
        Fields(payment).ShouldBe(["amount", "reference", "status", "receivedAt", "transactionId"]);
        (Number(payment, "amount"), FundHttp.Text(payment, "reference"), FundHttp.Text(payment, "status"), FundHttp.Text(payment, "transactionId"))
            .ShouldBe((239.30m, $"PE-{id.ToString("N")[..12].ToUpperInvariant()}", "None", null));

        await ShouldHaveTheDealsAndTheLinesAsync(world, id);

        var summary = (await ListAsync(world.Admin, world.FundId)).ShouldHaveSingleItem();
        Fields(summary).ShouldBe([
            "id", "status", "settled", "firstDay", "lastDay", "dayCount", "largestErrorPercent", "reachesThreshold", "currency", "dealCount",
            "firmPaymentAmount", "foundOn", "enteredAt"
        ]);
        (summary.GetProperty("id").GetGuid(), FundHttp.Text(summary, "status"), Flag(summary, "settled"), Number(summary, "dayCount"),
                Number(summary, "largestErrorPercent"), Number(summary, "dealCount"), Number(summary, "firmPaymentAmount"))
            .ShouldBe((id, "Draft", false, 2m, 0.49m, 5m, 239.30m));

        // R7: the check of a day names the error that has it. R12: a draft posts nothing.
        (await ChecksAsync(world.Admin, world.FundId, PricingErrorWorld.June(8), PricingErrorWorld.June(10)))
            .Select(check => FundHttp.Text(check, "pricingErrorId")).ShouldBe([id.ToString(), id.ToString(), null]);
        (await DealingDb.LinesAsync(world.FundId)).ShouldAllBe(line => line.Reason != UnitRegisterLineReason.PricingErrorCompensation);
    }

    private static async Task ShouldHaveTheDealsAndTheLinesAsync(PricingErrorWorld world, Guid id)
    {
        var list = await ReadAsync(world.Admin, Path(world.FundId, id, "deals"));
        (Number(list, "page"), Number(list, "pageSize"), Number(list, "totalCount")).ShouldBe((1m, 20m, 5m));
        var deals = list.GetProperty("items").EnumerateArray().ToList();
        Fields(deals[0]).ShouldBe([
            "dealingInstructionId", "pricingDay", "kind", "form", "accountId", "accountName", "customerId", "customerName", "publishedPrice",
            "correctPrice", "units", "amount", "correctUnits", "correctAmount", "unitsShort", "cashShort", "loss", "compensationLineId",
            "fundTaxLineId"
        ]);
        deals.Select(deal => (
                FundHttp.Text(deal, "pricingDay"), FundHttp.Text(deal, "customerName"), FundHttp.Text(deal, "kind"), FundHttp.Text(deal, "form"),
                Number(deal, "publishedPrice"), Number(deal, "correctPrice")))
            .ShouldBe([
                ("2021-06-08", "Sam Patel", "Application", null, 1.1059m, 1.1005m), ("2021-06-08", "Taylor Reid", "Application", null, 1.1059m, 1.1005m),
                ("2021-06-08", "Jordan Lee", "Redemption", "Units", 1.1059m, 1.1005m), ("2021-06-09", "Riley Chen", "Application", null, 1.1078m, 1.1025m),
                ("2021-06-09", "Casey Wong", "Redemption", "All", 1.1078m, 1.1025m)
            ]);
        deals.Select(deal => (
                Number(deal, "units"), Number(deal, "amount"), Number(deal, "correctUnits"), Number(deal, "correctAmount"), Number(deal, "unitsShort"),
                Number(deal, "cashShort"), Number(deal, "loss")))
            .ShouldBe([
                (18_084.8177m, 20_000m, 18_173.5574m, 20_000m, 88.7397m, 0m, 97.66m), (2_712.7226m, 3_000m, 2_726.0336m, 3_000m, 13.3110m, 0m, 14.65m),
                (5_000m, 5_529.50m, 5_000m, 5_502.50m, 0m, -27m, -27m), (451.3450m, 500m, 453.5147m, 500m, 2.1697m, 0m, 2.39m),
                (40_000m, 44_312m, 40_000m, 44_100m, 0m, -212m, -212m)
            ]);

        // By the Customer's name. Sam would get units now, and Taylor, who holds none any more, money.
        var lines = await LinesAsync(world.Admin, world.FundId, id);
        Fields(lines[0]).ShouldBe([
            "id", "accountId", "accountName", "customerId", "customerName", "position", "loss", "units", "amount", "belowMinimum", "remedy",
            "expectedRemedy", "transactionId", "dealingSettlementId", "settled", "appliedAt", "paidOutside", "documents", "rowVersion"
        ]);
        lines.Select(line => (
                FundHttp.Text(line, "customerName"), FundHttp.Text(line, "position"), Number(line, "loss"), Number(line, "units"), Number(line, "amount"),
                Flag(line, "belowMinimum"), FundHttp.Text(line, "expectedRemedy")))
            .ShouldBe([
                ("Casey Wong", "Advantaged", -212m, null, null, false, null), ("Jordan Lee", "Advantaged", -27m, null, null, false, null),
                ("Riley Chen", "Disadvantaged", 2.39m, 2.1697m, 2.39m, true, null), ("Sam Patel", "Disadvantaged", 97.66m, 88.7397m, 97.66m, false, "Units"),
                ("Taylor Reid", "Disadvantaged", 14.65m, 13.3110m, 14.65m, false, "Payment")
            ]);
        lines.ShouldAllBe(line => FundHttp.Text(line, "remedy") == null && Flag(line, "settled") == null && FundHttp.Text(line, "transactionId") == null);
        lines[3].GetProperty("accountId").GetGuid().ShouldBe(world.Sam.AccountId);
        lines[3].GetProperty("customerId").GetGuid().ShouldBe(world.Sam.Person.PublicId);
        lines[3].GetProperty("documents").GetProperty("notice").ValueKind.ShouldBe(JsonValueKind.Null);
        deals[0].GetProperty("compensationLineId").GetGuid().ShouldBe(lines[3].GetProperty("id").GetGuid());

        async Task<List<string?>> NamesAsync(string query) =>
            (await LinesAsync(world.Admin, world.FundId, id, query)).Select(line => FundHttp.Text(line, "customerName")).ToList();
        (await NamesAsync("?position=advantaged")).ShouldBe(["Casey Wong", "Jordan Lee"]);
        (await NamesAsync("?belowMinimum=true")).ShouldBe(["Riley Chen"]);
        (await NamesAsync("?remedy=Units")).ShouldBeEmpty();
        (await NamesAsync("?page=2&pageSize=2")).ShouldBe(["Riley Chen", "Sam Patel"]);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, Path(world.FundId, id, "compensation-lines") + "?position=Lucky", world.Admin),
            "Position", "Position must be one of Disadvantaged, Advantaged, Unaffected.");
    }

    /// <summary>R12, R13: the whole body again, with the same checks; the figures of what it had before are gone.</summary>
    [Test]
    public async Task ADraft_IsChangedAsAWhole_AndDeleted()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());

        // The Wednesday alone, by the second TenantAdmin, who becomes the person who entered it.
        (await ChangeAsync(world.SecondAdmin, world.FundId, id, Body(
                new { cause = " The Tuesday was right. ", noticeText = (string?)null }, (PricingErrorWorld.June(9), 1_121_550.00m))))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "status"), FundHttp.Text(item, "cause"), FundHttp.Text(item, "noticeText"), FundHttp.Text(item, "firstDay"), Number(item, "dealCount"))
            .ShouldBe(("Draft", "The Tuesday was right.", null, "2021-06-09", 2m));
        (Number(item.GetProperty("firmPayment"), "amount"), FundHttp.Text(item.GetProperty("enteredBy"), "name")).ShouldBe((212.15m, "Tia Admin"));
        (await LinesAsync(world.Admin, world.FundId, id)).Select(line => FundHttp.Text(line, "customerName")).ShouldBe(["Casey Wong", "Riley Chen"]);

        // The day that it let go of is free, and the one it kept is not.
        var other = await RecordAsync(world.Admin, world.FundId, Body(null, (PricingErrorWorld.June(8), 1_102_160.00m)));
        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(world.Admin, world.FundId, id, ExampleBody()), "Days[0].Date", "2021-06-08 is already in a pricing error of this fund.");

        (await TenantHttp.Send(HttpMethod.Delete, Path(world.FundId, id), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Get, Path(world.FundId, id), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ListAsync(world.Admin, world.FundId)).ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(other);
        (await ChangeAsync(world.Admin, world.FundId, other, ExampleBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>R10: each reason a day cannot be in an error, at its own place in the body.</summary>
    [Test]
    public async Task ADayThatCannotBeInAnError_IsNamedAtItsPlace()
    {
        var world = await QuietAsync();
        await world.ChangeAsync(3, 100_000m);
        await world.RunAsync(3);
        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, Day(3), "release", new { reason = "The market moved." })).IsSuccessStatusCode.ShouldBeTrue();
        await RecordAsync(world.Admin, world.FundId, Body(null, (Day(1), 990_000m)));

        var response = await PostAsync(world.Admin, world.FundId, Body(
            null, (Day(5), 1m), (Day(0), 1m), (Day(3), 1m), (Day(1), 1m), (Day(2), 990_000m), (Day(2), 991_000m)));

        await ShouldHaveErrorsAsync(response, new()
        {
            ["Days[0].Date"] = $"No unit price was published for {Text(Day(5))}.",
            ["Days[1].Date"] = $"The price of {Text(Day(0))} was the launch price: no unit was on issue.",
            ["Days[2].Date"] = $"The dealing of {Text(Day(3))} is not done yet.",
            ["Days[3].Date"] = $"{Text(Day(1))} is already in a pricing error of this fund.",
            ["Days[5].Date"] = $"{Text(Day(2))} is named twice."
        });
    }

    /// <summary>R11.</summary>
    [Test]
    public async Task ANetAssetValueThatCannotBeRight_IsRefused()
    {
        var world = await QuietAsync();

        foreach (var (value, message) in new[]
                 {
                     (0m, "CorrectNetAssetValue must be above 0, with at most 2 decimal places."),
                     (-1m, "CorrectNetAssetValue must be above 0, with at most 2 decimal places."),
                     (990_000.001m, "CorrectNetAssetValue must be above 0, with at most 2 decimal places."),
                     (1_000_010m, $"The correct price of {Text(Day(2))} is the published price, 1.0000."),
                     (0.01m, $"This value gives {Text(Day(2))} no price above 0."),
                     (99_999_999_999_999_999m, $"The figures of {Text(Day(2))} at this value are too large to store. Check the value.")
                 })
        {
            await ShouldHaveErrorsAsync(
                await PostAsync(world.Admin, world.FundId, Body(null, (Day(1), 990_000m), (Day(2), value))),
                new() { ["Days[1].CorrectNetAssetValue"] = message });
        }

        (await ListAsync(world.Admin, world.FundId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ABody_KeepsItsShape()
    {
        var world = await QuietAsync();
        var id = await RecordAsync(world.Admin, world.FundId, Body(new { noticeText = "  " }, (Day(1), 990_000m)));
        FundHttp.Text(await ItemAsync(world.Admin, world.FundId, id), "noticeText").ShouldBeNull();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        foreach (var send in new Func<Dictionary<string, object?>, Task<HttpResponseMessage>>[]
                 {
                     body => PostAsync(world.Admin, world.FundId, body), body => ChangeAsync(world.Admin, world.FundId, id, body)
                 })
        {
            await ShouldNameAsync(await send(new() { ["cause"] = " " }), "Cause", "FoundOn", "Days");
            await ShouldNameAsync(await send(Body(new { cause = new string('c', 2_001), noticeText = new string('n', 1_001) }, (Day(2), 990_000m))), "Cause", "NoticeText");
            await ShouldNameAsync(await send(Body(new { days = new object[] { new { }, new { date = Day(2) } } })), "Days[0].Date", "Days[0].CorrectNetAssetValue", "Days[1].CorrectNetAssetValue");
            await ShouldNameAsync(await send(Body(new { days = Enumerable.Range(0, 367).Select(day => new { date = Day(2).AddDays(day), correctNetAssetValue = 1m }) })), "Days");
            await FundHttp.ShouldRefuseAsync(await send(Body(new { tenantId = Guid.NewGuid() }, (Day(2), 990_000m))), "TenantId", "TenantId cannot be set.");
            foreach (var foundOn in new[] { tomorrow, Day(1) })
            {
                await FundHttp.ShouldRefuseAsync(
                    await send(Body(new { foundOn }, (Day(2), 990_000m))), "FoundOn",
                    "FoundOn must be on or after the first day of the error and not after today (UTC).");
            }
        }

        await ShouldNameAsync(await ChangeAsync(world.Admin, world.FundId, id, Body(new { rowVersion = (string?)null }, (Day(2), 990_000m))), "RowVersion");
        var stale = await ChangeAsync(world.Admin, world.FundId, id, Body(new { rowVersion = DealingHttp.StaleRowVersion }, (Day(2), 990_000m)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
    }

    /// <summary>R12: the fund has a unit and is Open.</summary>
    [Test]
    public async Task AFundWithNoUnit_AndAClosedOne_TakeNone()
    {
        var world = await QuietAsync();
        var empty = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");

        await FundHttp.ShouldRefuseAsync(await PostAsync(world.Admin, empty, Body(null, (Day(1), 990_000m))), "", "The fund has no unit.");
        (await ListAsync(world.Admin, empty)).ShouldBeEmpty();
        await FundUnitHttp.SetUpAsync(world.Admin, empty, new { symbol = "NGF" });
        (await FundHttp.SetOpenAsync(world.Admin, empty, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await PostAsync(world.Admin, empty, Body(null, (Day(1), 990_000m))), "", "The fund is closed.");
    }

    private static async Task ShouldHaveErrorsAsync(HttpResponseMessage response, Dictionary<string, string> expected)
    {
        var errors = (await FundHttp.JsonAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.EnumerateObject().ToDictionary(field => field.Name, field => field.Value.EnumerateArray().Single().GetString()!).ShouldBe(expected, ignoreOrder: true);
    }

    private static async Task ShouldNameAsync(HttpResponseMessage response, params string[] fields) =>
        (await FundHttp.JsonAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors").EnumerateObject().Select(field => field.Name)
        .ShouldBe(fields, ignoreOrder: true);
}
