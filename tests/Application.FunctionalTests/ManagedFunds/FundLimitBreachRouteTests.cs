using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-limits R17, R18, R32, R34 (docs/features/fund-limits.md): the breaches of a fund by their routes, on the week of §1.1.</summary>
[Parallelizable]
public class FundLimitBreachRouteTests : TestBase
{
    private const string MeasuredMessage = "A breach that the platform measured is ended by a check and cannot be withdrawn.";

    private static DateOnly Today => FundChargeHttp.Today;

    /// <summary>§1.1: the breach of the shares of the Monday to the Thursday, and the two of the investors, which are open.</summary>
    private static async Task<(FundLimitWorld World, Guid Shares)> WithBreachesAsync()
    {
        var world = await CreateAsync();
        await world.SellAsync();
        await world.RunAsync(NextFriday);
        return (world, (await FundLimitDb.BreachesAsync(world.FundId))[0].PublicId);
    }

    /// <summary>R17: a fund needs no unit, and a Closed one is served.</summary>
    [Test]
    public async Task APerson_RecordsABreach_AndEndsIt()
    {
        var world = await CreateAsync();

        var response = await PostAsync(world.Admin, BreachesPath(world.FundId), RecordBody(Friday, new { title = "  Shareholding in KORU Limited above 20%  " }));

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(BreachesPath(world.FundId, id));
        var item = await BreachAsync(world.Fund.Officer, world.FundId, id);
        Fields(item).ShouldBe(
        [
            "id", "source", "group", "kind", "category", "title", "description", "status", "endReason", "firstDay", "lastDay", "days", "firstMeasured",
            "lastMeasured", "peakMeasured", "min", "max", "netAssetValueOnFirstDay", "currency", "foundAt", "recordedBy", "withdrawn", "assessed", "outcome",
            "awareOn", "assessments", "rowVersion"
        ], ignoreOrder: true);
        (FundHttp.Text(item, "source"), FundHttp.Text(item, "group"), FundHttp.Text(item, "kind"), FundHttp.Text(item, "title"), FundHttp.Text(item, "description"),
                FundHttp.Text(item, "status"), FundHttp.Text(item, "firstDay"), FundHttp.Text(item, "lastDay"), Number(item, "days"), FundHttp.Text(item, "currency"))
            .ShouldBe(("Recorded", "PieRequirement", null, "Shareholding in KORU Limited above 20%", "The share register shows 21%.", "Open", Text(Friday), null,
                Today.DayNumber - Friday.DayNumber + 1, "NZD"));
        Number(item, "netAssetValueOnFirstDay").ShouldBe((await FundValuationDb.StoredAsync(world.FundId)).Single().NetAssetValue);
        FundHttp.Text(item.GetProperty("recordedBy"), "name").ShouldBe("Tess Admin");

        var ended = await EndOrWithdrawAsync(world.Admin, world.FundId, id, "end", new { lastDay = Monday });
        ended.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        item = await BreachAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "status"), FundHttp.Text(item, "endReason"), FundHttp.Text(item, "lastDay"), Number(item, "days")).ShouldBe(
            ("Ended", "ByPerson", Text(Monday), 4m));
        await FundHttp.ShouldRefuseAsync(await EndOrWithdrawAsync(world.Admin, world.FundId, id, "end", new { lastDay = Monday }), "", "The breach is not open.");

        var bare = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        await FundValuationDb.StartOnAsync(bare, Friday);
        (await FundHttp.SetOpenAsync(world.Admin, bare, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        item = await BreachAsync(world.Admin, bare, await RecordAsync(world.Admin, bare, Monday, new { group = "InvestmentPolicy" }));
        (FundHttp.Text(item, "group"), item.GetProperty("netAssetValueOnFirstDay").ValueKind).ShouldBe(("InvestmentPolicy", JsonValueKind.Null));
    }

    /// <summary>R17: kept with the reason, and in no count.</summary>
    [Test]
    public async Task ARecordedBreach_IsWithdrawn_AlsoAfterItsEnd()
    {
        var world = await CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, Friday);
        (await CountsAsync(world)).ShouldBe((1, 1));
        (await EndOrWithdrawAsync(world.Admin, world.FundId, id, "end", new { lastDay = Monday })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountsAsync(world)).ShouldBe((0, 1));

        (await EndOrWithdrawAsync(world.Admin, world.FundId, id, "withdraw", new { reason = " The register showed 12%. " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await BreachAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "status"), FundHttp.Text(item, "endReason"), FundHttp.Text(item, "lastDay")).ShouldBe(("Withdrawn", null, Text(Monday)));
        var withdrawn = item.GetProperty("withdrawn");
        Fields(withdrawn).ShouldBe(["reason", "by", "at"]);
        (FundHttp.Text(withdrawn, "reason"), FundHttp.Text(withdrawn.GetProperty("by"), "name")).ShouldBe(
            ("The register showed 12%.", "Tess Admin"));
        (await CountsAsync(world)).ShouldBe((0, 0));
        await FundHttp.ShouldRefuseAsync(await EndOrWithdrawAsync(world.Admin, world.FundId, id, "withdraw", new { reason = "Again" }), "", "The breach is withdrawn.");
        await FundHttp.ShouldRefuseAsync(
            await PostAsync(world.Admin, BreachesPath(world.FundId, id, "/assessments"), AssessBody(Monday, new { outcome = "RequirementNotMet" })), "",
            "The breach is withdrawn.");
    }

    /// <summary>R15, R17: only a check opens and ends a measured breach.</summary>
    [Test]
    public async Task AMeasuredBreach_IsEndedAndWithdrawnByNobody()
    {
        var (world, _) = await WithBreachesAsync();
        foreach (var breach in await FundLimitDb.BreachesAsync(world.FundId))
        {
            await FundHttp.ShouldRefuseAsync(await EndOrWithdrawAsync(world.Admin, world.FundId, breach.PublicId, "end", new { lastDay = Today }), "", MeasuredMessage);
            await FundHttp.ShouldRefuseAsync(await EndOrWithdrawAsync(world.Admin, world.FundId, breach.PublicId, "withdraw", new { reason = "Wrong" }), "", MeasuredMessage);
        }
    }

    [Test]
    public async Task ABodyOutsideItsShape_IsRefused()
    {
        var world = await CreateAsync();
        const string firstDay = "FirstDay must be from the start day of the fund to today (UTC).";
        const string lastDay = "LastDay must be from the first day of the breach to today (UTC).";
        foreach (var (with, field, message) in new (object, string, string)[]
                 {
                     (new { group = "pieRequirement" }, "Group", "Group must be InvestmentPolicy or PieRequirement."),
                     (new { group = "1" }, "Group", "Group must be InvestmentPolicy or PieRequirement."),
                     (new { title = " " }, "Title", "Title must be 1 to 200 characters."),
                     (new { title = new string('t', 201) }, "Title", "Title must be 1 to 200 characters."),
                     (new { description = (string?)null }, "Description", "Description must be 1 to 2000 characters."),
                     (new { firstDay = (DateOnly?)null }, "FirstDay", firstDay), (new { firstDay = Friday.AddDays(-1) }, "FirstDay", firstDay),
                     (new { firstDay = Today.AddDays(1) }, "FirstDay", firstDay)
                 })
        {
            await FundHttp.ShouldRefuseAsync(await PostAsync(world.Admin, BreachesPath(world.FundId), RecordBody(Friday, with)), field, message);
        }

        (await PostAsync(world.Admin, BreachesPath(world.FundId), RecordBody(Friday, new { tenantId = world.Fund.Tenant.PublicId }))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await FundLimitDb.BreachesAsync(world.FundId)).ShouldBeEmpty();

        var id = await RecordAsync(world.Admin, world.FundId, Monday);
        foreach (var day in new DateOnly?[] { Monday.AddDays(-1), Today.AddDays(1), null })
        {
            await FundHttp.ShouldRefuseAsync(await EndOrWithdrawAsync(world.Admin, world.FundId, id, "end", new { lastDay = day }), "LastDay", lastDay);
        }

        foreach (var reason in new[] { null, " ", new string('r', 501) })
        {
            await FundHttp.ShouldRefuseAsync(
                await EndOrWithdrawAsync(world.Admin, world.FundId, id, "withdraw", new { reason }), "Reason", "Reason must be 1 to 500 characters.");
        }

        foreach (var (step, with) in new (string, object)[] { ("end", new { lastDay = Monday }), ("withdraw", new { reason = "Wrong" }) })
        {
            (await PostAsync(world.Admin, BreachesPath(world.FundId, id, $"/{step}"), FundUnitHttp.With([], with))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            var stale = await PostAsync(
                world.Admin, BreachesPath(world.FundId, id, $"/{step}"),
                FundUnitHttp.With(new Dictionary<string, object?> { ["rowVersion"] = FundChargeHttp.AnyRowVersion }, with));
            FundHttp.Text(await FundHttp.JsonAsync(stale, HttpStatusCode.Conflict), "code").ShouldBe("stale_row_version");
        }
    }

    /// <summary>R1, R32: a TenantAdmin writes; a ComplianceOfficer and a SystemAdmin read; another Tenant, and another fund, find no breach.</summary>
    [Test]
    public async Task WhoMayReadAndWrite()
    {
        var world = await CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var otherFund = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        var id = await RecordAsync(world.Admin, world.FundId, Friday);
        foreach (var (token, fundId, read, write) in new[]
                 {
                     (null, world.FundId, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized),
                     (world.Fund.Officer, world.FundId, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.Fund.System, world.FundId, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.Fund.Adviser, world.FundId, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (world.Fund.Customer, world.FundId, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (south.Admin, world.FundId, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
                     (world.Admin, otherFund, HttpStatusCode.NotFound, HttpStatusCode.NotFound)
                 })
        {
            (await GetAsync(token, BreachesPath(fundId, id))).StatusCode.ShouldBe(read);
            (await PostAsync(token, BreachesPath(fundId, id, "/end"), new() { ["lastDay"] = Monday, ["rowVersion"] = FundChargeHttp.AnyRowVersion })).StatusCode
                .ShouldBe(write);
            (await PostAsync(token, BreachesPath(fundId, id, "/withdraw"), new() { ["reason"] = "Wrong", ["rowVersion"] = FundChargeHttp.AnyRowVersion })).StatusCode
                .ShouldBe(write);
            if (fundId == world.FundId)
            {
                (await GetAsync(token, BreachesPath(fundId))).StatusCode.ShouldBe(read);
                (await PostAsync(token, BreachesPath(fundId), RecordBody(Friday))).StatusCode.ShouldBe(write);
            }
        }
    }

    /// <summary>R32: the breach of §1.1 as the item has it.</summary>
    [Test]
    public async Task TheItemOfTheExample()
    {
        var (world, shares) = await WithBreachesAsync();

        var item = await BreachAsync(world.Fund.System, world.FundId, shares);

        (FundHttp.Text(item, "source"), FundHttp.Text(item, "group"), FundHttp.Text(item, "kind"), FundHttp.Text(item, "category"), FundHttp.Text(item, "title"),
            FundHttp.Text(item, "status"), FundHttp.Text(item, "endReason")).ShouldBe(
            ("Measured", "InvestmentPolicy", "MixRange", "AustralasianEquities", null, "Ended", "BackInside"));
        (FundHttp.Text(item, "firstDay"), FundHttp.Text(item, "lastDay"), Number(item, "days"), Number(item, "min"), Number(item, "max")).ShouldBe(
            (Text(Monday), Text(Thursday), 4m, 35m, 50m));
        (item.GetProperty("firstMeasured").GetRawText(), item.GetProperty("lastMeasured").GetRawText(), item.GetProperty("peakMeasured").GetRawText()).ShouldBe(
            ("50.19", "50.53", "50.70"));
        (item.GetProperty("recordedBy").ValueKind, item.GetProperty("withdrawn").ValueKind, item.GetProperty("assessed").GetBoolean(),
            item.GetProperty("assessments").GetArrayLength()).ShouldBe((JsonValueKind.Null, JsonValueKind.Null, false, 0));
        var investors = (await FundLimitDb.BreachesAsync(world.FundId)).Single(row => row.Kind == FundLimitKind.MinimumInvestors).PublicId;
        (await BreachAsync(world.Admin, world.FundId, investors)).GetProperty("firstMeasured").GetRawText().ShouldBe("2");
    }

    private static async Task<(decimal? Open, decimal? Unassessed)> CountsAsync(FundLimitWorld world)
    {
        var item = await FundHttp.GetAsync(world.Admin, world.FundId);
        var listed = (await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == world.FundId);
        (Number(listed, "openLimitBreaches"), Number(listed, "unassessedLimitBreaches")).ShouldBe(
            (Number(item, "openLimitBreaches"), Number(item, "unassessedLimitBreaches")));
        return (Number(item, "openLimitBreaches"), Number(item, "unassessedLimitBreaches"));
    }
}
