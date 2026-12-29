using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-update R1, R7, R8 and R46 (docs/features/fund-update.md): what a fund aims to hold, by its routes.</summary>
[Parallelizable]
public class FundTargetInvestmentMixRouteTests : TestBase
{
    private const string ExampleRows =
        """[{"category":"CashAndCashEquivalents","percent":10,"min":null,"max":null},{"category":"InternationalFixedInterest","percent":5,"min":null,"max":null},{"category":"AustralasianEquities","percent":45,"min":null,"max":null},{"category":"InternationalEquities","percent":30,"min":null,"max":null},{"category":"ListedProperty","percent":10,"min":null,"max":null}]""";

    private const string AllCash = """[{"category":"CashAndCashEquivalents","percent":100,"min":null,"max":null}]""";

    private static DateOnly Today => FundChargeHttp.Today;

    [Test]
    public async Task TheFirstRow_HoldsFromTheFirstDay_AndIsOnTheFund()
    {
        var world = await FundWorld.CreateAsync();
        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("targetInvestmentMix").ValueKind.ShouldBe(JsonValueKind.Null);

        var response = await PostMixAsync(world.Admin, world.FundId, MixBody());

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(MixesPath(world.FundId, id));
        foreach (var token in new[] { world.Admin, world.Officer, world.System })
        {
            var item = await ReadAsync(token, MixesPath(world.FundId, id));
            Fields(item).ShouldBe(["id", "effectiveFrom", "rows", "state", "rowVersion"]);
            (item.GetProperty("id").GetGuid(), FundHttp.Text(item, "effectiveFrom"), FundHttp.Text(item, "state")).ShouldBe((id, null, "InEffect"));
            item.GetProperty("rows").GetRawText().ShouldBe(ExampleRows);
        }

        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("targetInvestmentMix").GetRawText().ShouldBe(ExampleRows);
        (await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items")[0].GetProperty("targetInvestmentMix").GetRawText().ShouldBe(ExampleRows);
    }

    private static object Row(string category, decimal? percent, decimal? min = null, decimal? max = null) => new { category, percent, min, max };

    /// <summary>Fund-limits R5: a range is written with its row, read with it and on the fund, and replaced with it while it is pending.</summary>
    [Test]
    public async Task ARange_IsWrittenAndReadWithItsRow()
    {
        const string ranges = """[{"category":"CashAndCashEquivalents","percent":100,"min":90,"max":100},{"category":"Other","percent":0,"min":0,"max":2}]""";
        var world = await FundWorld.CreateAsync();
        object[] rows = [Row("Other", 0m, 0m, 2m), Row("CashAndCashEquivalents", 100m, 90m, 100m)];

        var first = await AddMixAsync(world.Admin, world.FundId, MixBody(new { rows }));
        var pending = await AddMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(1) }));

        (await ReadAsync(world.Officer, MixesPath(world.FundId, first))).GetProperty("rows").GetRawText().ShouldBe(ranges);
        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("targetInvestmentMix").GetRawText().ShouldBe(ranges);
        var rowVersion = await RowVersionAsync(world, pending);
        (await PutAsync(world.Admin, world.FundId, pending, MixBody(new { effectiveFrom = Today.AddDays(1), rowVersion, rows }))).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(world.Admin, MixesPath(world.FundId, pending))).GetProperty("rows").GetRawText().ShouldBe(ranges);

        // The range of a day that has come never moves.
        var inEffect = MixBody(new { effectiveFrom = Today.AddDays(5), rowVersion = await RowVersionAsync(world, first), rows });
        FundHttp.Text(await FundHttp.JsonAsync(await PutAsync(world.Admin, world.FundId, first, inEffect), HttpStatusCode.Conflict), "code")
            .ShouldBe("target_investment_mix_in_effect");
    }

    /// <summary>Fund-limits R5: on a create and on a change.</summary>
    [Test]
    public async Task ARowThatHasNoWholeRange_IsRefused()
    {
        const string message =
            "A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.";
        var world = await FundWorld.CreateAsync();
        await AddMixAsync(world.Admin, world.FundId);
        var effectiveFrom = Today.AddDays(1);
        var pending = await AddMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom }));
        var rowVersion = await RowVersionAsync(world, pending);

        foreach (var row in new[] { Row("Other", 100m, 90m), Row("Other", 100m, null, 100m), Row("Other", 100m, 90m, 99m), Row("Other", 100m, 89.5m, 100m) })
        {
            await FundHttp.ShouldRefuseAsync(
                await PostMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(2), rows = new[] { row } })), "Rows", message);
            await FundHttp.ShouldRefuseAsync(
                await PutAsync(world.Admin, world.FundId, pending, MixBody(new { effectiveFrom, rowVersion, rows = new[] { row } })), "Rows", message);
        }

        // A percentage that is missing is no percentage of 0.
        await FundHttp.ShouldRefuseAsync(
            await PostMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(2), rows = new[] { Row("Cash", 100m), Row("Other", null, 0m, 2m) } })),
            "Rows", FundTargetInvestmentMix.RowsMessage);
    }

    /// <summary>R8: a pending row is replaced and deleted. The fund keeps the mix of today.</summary>
    [Test]
    public async Task APendingRow_IsChangedAndDeleted()
    {
        var world = await FundWorld.CreateAsync();
        var first = await AddMixAsync(world.Admin, world.FundId);
        var later = await AddMixAsync(
            world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(20) }, ("CashAndCashEquivalents", 60m), ("Other", 40m)));
        var soon = await AddMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(1) }));

        var list = await ReadAsync(world.Admin, MixesPath(world.FundId));
        list.GetProperty("items").EnumerateArray().Select(row => (row.GetProperty("id").GetGuid(), FundHttp.Text(row, "state")))
            .ShouldBe([(first, "InEffect"), (soon, "Pending"), (later, "Pending")]);
        (Number(list, "page"), Number(list, "pageSize"), Number(list, "totalCount")).ShouldBe((1, 20, 3));

        // The rows alone change: the row version moves with them.
        var rowVersion = await RowVersionAsync(world, later);
        var body = MixBody(new { effectiveFrom = Today.AddDays(20), rowVersion }, ("CashAndCashEquivalents", 100m));
        (await PutAsync(world.Admin, world.FundId, later, body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var changed = await ReadAsync(world.Admin, MixesPath(world.FundId, later));
        changed.GetProperty("rows").GetRawText().ShouldBe(AllCash);
        FundHttp.Text(await FundHttp.JsonAsync(await PutAsync(world.Admin, world.FundId, later, body), HttpStatusCode.Conflict), "code")
            .ShouldBe("stale_row_version");

        (await DeleteAsync(world.Admin, world.FundId, later)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(world.Admin, MixesPath(world.FundId, later))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("targetInvestmentMix").GetRawText().ShouldBe(ExampleRows);
    }

    /// <summary>R8: the first row, and a row whose first day has come.</summary>
    [Test]
    public async Task ARowInEffect_NeverChanges()
    {
        var world = await FundWorld.CreateAsync();
        var first = await AddMixAsync(world.Admin, world.FundId);
        var second = await AddMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(1) }, ("CashAndCashEquivalents", 100m)));
        await FundIncomeDb.InDbAsync(db => Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlInterpolatedAsync(
            db.Database, $"UPDATE [FundTargetInvestmentMixes] SET [EffectiveFrom] = {Today} WHERE [PublicId] = {second}"));

        foreach (var id in new[] { first, second })
        {
            var change = await PutAsync(
                world.Admin, world.FundId, id, MixBody(new { effectiveFrom = Today.AddDays(5), rowVersion = await RowVersionAsync(world, id) }));
            foreach (var response in new[] { change, await DeleteAsync(world.Admin, world.FundId, id) })
            {
                FundHttp.Text(await FundHttp.JsonAsync(response, HttpStatusCode.Conflict), "code").ShouldBe("target_investment_mix_in_effect");
            }
        }

        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("targetInvestmentMix").GetRawText().ShouldBe(AllCash);
    }

    [Test]
    public async Task ABodyThatIsNoMix_IsRefused()
    {
        const string rows = "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";
        const string firstDay = "EffectiveFrom must be after today (UTC).";
        var world = await FundWorld.CreateAsync();

        await ShouldRefuse(MixBody(new { effectiveFrom = Today.AddDays(1) }), "EffectiveFrom",
            "The first target mix of a fund holds from its first day and takes no EffectiveFrom.");
        await AddMixAsync(world.Admin, world.FundId);
        await ShouldRefuse(MixBody(), "EffectiveFrom", firstDay);
        await ShouldRefuse(MixBody(new { effectiveFrom = Today }), "EffectiveFrom", firstDay);
        var pending = await AddMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom = Today.AddDays(1) }));
        await ShouldRefuse(MixBody(new { effectiveFrom = Today.AddDays(1) }), "EffectiveFrom", "The fund already has a target investment mix from this date.");

        var effectiveFrom = Today.AddDays(2);
        await ShouldRefuse(MixBody(new { effectiveFrom, rows = Array.Empty<object>() }), "Rows", rows);
        await ShouldRefuse(MixBody(new { effectiveFrom, rows = (object?)null }), "Rows", rows);
        await ShouldRefuse(MixBody(new { effectiveFrom }, ("Other", 99m)), "Rows", rows);
        await ShouldRefuse(MixBody(new { effectiveFrom }, ("Other", 50m), ("Other", 50m)), "Rows", rows);
        await ShouldRefuse(MixBody(new { effectiveFrom }, ("Unknown", 100m)), "Rows", rows);
        await ShouldRefuse(MixBody(new { effectiveFrom }, ("Other", 99.5m), ("ListedProperty", 0.5m)), "Rows", rows);
        (await PostMixAsync(world.Admin, world.FundId, MixBody(new { effectiveFrom, tenantId = world.Tenant.PublicId }))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await PutAsync(world.Admin, world.FundId, pending, MixBody(new { effectiveFrom }))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldRefuse(MixBody(new { effectiveFrom }), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(await DeleteAsync(world.Admin, world.FundId, pending), "", "The fund is closed.");

        async Task ShouldRefuse(Dictionary<string, object?> body, string field, string message) =>
            await FundHttp.ShouldRefuseAsync(await PostMixAsync(world.Admin, world.FundId, body), field, message);
    }

    /// <summary>R1: a TenantAdmin writes; a ComplianceOfficer and a SystemAdmin read; another Tenant, and another fund, find no mix.</summary>
    [Test]
    public async Task OthersCannotReadOrWriteThem()
    {
        var world = await FundWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var id = await AddMixAsync(world.Admin, world.FundId);
        var otherFund = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        var body = MixBody(new { effectiveFrom = Today.AddDays(1), rowVersion = FundChargeHttp.AnyRowVersion });

        foreach (var (token, fundId, read, write) in new[]
                 {
                     (null, world.FundId, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized),
                     (world.Officer, world.FundId, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.System, world.FundId, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.Adviser, world.FundId, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (world.Customer, world.FundId, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (south.Admin, world.FundId, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
                     (world.Admin, otherFund, HttpStatusCode.NotFound, HttpStatusCode.NotFound)
                 })
        {
            (await GetAsync(token, MixesPath(fundId, id))).StatusCode.ShouldBe(read);
            (await PutAsync(token, fundId, id, body)).StatusCode.ShouldBe(write);
            (await DeleteAsync(token, fundId, id)).StatusCode.ShouldBe(write);
            if (fundId == world.FundId)
            {
                (await GetAsync(token, MixesPath(fundId))).StatusCode.ShouldBe(read);
                (await PostMixAsync(token, fundId, body)).StatusCode.ShouldBe(write);
            }
        }
    }

    private static Task<HttpResponseMessage> PutAsync(string? token, Guid fundId, Guid mixId, Dictionary<string, object?> body) =>
        TenantHttp.Send(HttpMethod.Put, MixesPath(fundId, mixId), token, body);

    private static Task<HttpResponseMessage> DeleteAsync(string? token, Guid fundId, Guid mixId) =>
        TenantHttp.Send(HttpMethod.Delete, MixesPath(fundId, mixId), token);

    private static async Task<string> RowVersionAsync(FundWorld world, Guid mixId) =>
        FundHttp.Text(await ReadAsync(world.Admin, MixesPath(world.FundId, mixId)), "rowVersion")!;
}
