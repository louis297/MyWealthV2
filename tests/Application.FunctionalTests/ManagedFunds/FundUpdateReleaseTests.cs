using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-update R40 to R43 (docs/features/fund-update.md): the release of a fund update, its withdrawal, and what an Adviser and a
/// Customer read of it.</summary>
[Parallelizable]
public class FundUpdateReleaseTests : TestBase
{
    private const string March = "2000-03-31";
    private const string December = "1999-12-31";
    private const string NotTheExecution = "The execution is not a finished Fund Update of this fund and quarter.";

    private static async Task<FundUpdateWorld> CreateAsync()
    {
        var world = await FundUpdateWorld.CreateAsync();
        await FundUpdateReportHttp.GrantAsync(world);
        return world;
    }

    private static string ReleasedPath(Guid fundId, string rest = "") => $"/dealing-funds/{fundId}/fund-updates{rest}";

    private static Task<HttpResponseMessage> ReleaseAsync(string? token, Guid fundId, string quarterEnd, object body) =>
        TenantHttp.Send(HttpMethod.Post, UpdatesPath(fundId, $"/{quarterEnd}/release"), token, body);

    private static Task<HttpResponseMessage> WithdrawAsync(string? token, Guid fundId, string quarterEnd, object body) =>
        TenantHttp.Send(HttpMethod.Post, UpdatesPath(fundId, $"/{quarterEnd}/withdraw"), token, body);

    private static async Task ReleaseAsync(FundUpdateWorld world, string quarterEnd, Guid executionId) =>
        (await ReleaseAsync(world.Admin, world.FundId, quarterEnd, new { executionId })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private static async Task<List<string?>> ReleasedAsync(string token, Guid fundId) =>
        [.. (await ReadAsync(token, ReleasedPath(fundId))).GetProperty("items").EnumerateArray().Select(row => FundHttp.Text(row, "quarterEnd"))];

    /// <summary>The execution and the state of each release of a quarter end, the newest first.</summary>
    private static async Task<List<(Guid Execution, bool Current, bool Replaced, string? Withdrawn)>> HistoryAsync(FundUpdateWorld world, string quarterEnd) =>
    [
        .. (await ReadAsync(world.Admin, UpdatesPath(world.FundId, $"/{quarterEnd}"))).GetProperty("releases").EnumerateArray().Select(row => (
            row.GetProperty("executionId").GetGuid(), Flag(row, "current")!.Value, row.GetProperty("replacedAt").ValueKind != JsonValueKind.Null,
            row.GetProperty("withdrawn") is { ValueKind: JsonValueKind.Object } withdrawn ? FundHttp.Text(withdrawn, "reason") : null))
    ];

    /// <summary>What the three lists of funds say is the latest update.</summary>
    private static async Task<string?> LatestAsync(FundUpdateWorld world)
    {
        var dealing = FundHttp.Text((await DealingHttp.FundsAsync(world.Fund.Customer)).ShouldHaveSingleItem(), "latestFundUpdate");
        FundHttp.Text(await FundHttp.GetAsync(world.Admin, world.FundId), "latestFundUpdate").ShouldBe(dealing);
        FundHttp.Text((await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items")[0], "latestFundUpdate").ShouldBe(dealing);
        return dealing;
    }

    [Test]
    public async Task AReleasedUpdate_IsReadByEveryoneOfTheFirm()
    {
        var world = await CreateAsync();
        var execution = await FundUpdateReportHttp.PrintAsync(world);
        (await ReleasedAsync(world.Fund.Customer, world.FundId)).ShouldBeEmpty();
        (await GetAsync(world.Fund.Customer, ReleasedPath(world.FundId, $"/{March}/download"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LatestAsync(world)).ShouldBeNull();

        await ReleaseAsync(world, March, execution);

        var pdf = await (await GetAsync(world.Admin, $"/reports/executions/{execution}/download")).Content.ReadAsByteArrayAsync();
        pdf.Length.ShouldBeGreaterThan(10_000);
        foreach (var token in new[] { world.Admin, world.Fund.Adviser, world.Fund.Officer, world.Fund.Customer })
        {
            var item = (await ReadAsync(token, ReleasedPath(world.FundId))).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
            Fields(item).ShouldBe(["quarterEnd", "releasedAt"]);
            FundHttp.Text(item, "quarterEnd").ShouldBe(March);

            var download = await GetAsync(token, ReleasedPath(world.FundId, $"/{March}/download"));
            download.StatusCode.ShouldBe(HttpStatusCode.OK);
            download.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
            (download.Content.Headers.ContentDisposition!.DispositionType, download.Content.Headers.ContentDisposition.FileName!.Trim('"'))
                .ShouldBe(("attachment", "fund-update-NBF-2000-03-31.pdf"));
            (await download.Content.ReadAsByteArrayAsync()).ShouldBe(pdf);
        }

        // R43: the execution itself stays with the people who read the reports of the firm.
        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
        {
            (await GetAsync(token, $"/reports/executions/{execution}/download")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await LatestAsync(world)).ShouldBe(March);
        var quarter = (await ReadAsync(world.Admin, UpdatesPath(world.FundId, "?pageSize=100"))).GetProperty("items").EnumerateArray()
            .Concat((await ReadAsync(world.Admin, UpdatesPath(world.FundId, "?pageSize=100&page=2"))).GetProperty("items").EnumerateArray())
            .Where(row => row.GetProperty("release").ValueKind != JsonValueKind.Null).ShouldHaveSingleItem();
        FundHttp.Text(quarter, "quarterEnd").ShouldBe(March);
        Fields(quarter.GetProperty("release")).ShouldBe(["id", "executionId", "releasedBy", "releasedAt"]);
        var release = (await ReadAsync(world.Admin, UpdatesPath(world.FundId, $"/{March}"))).GetProperty("releases").EnumerateArray().ShouldHaveSingleItem();
        Fields(release).ShouldBe(["id", "executionId", "current", "releasedBy", "releasedAt", "replacedAt", "withdrawn"]);
        Fields(release.GetProperty("releasedBy")).ShouldBe(["id", "name"]);
        (release.GetProperty("id").GetGuid(), release.GetProperty("executionId").GetGuid(), Flag(release, "current"))
            .ShouldBe((quarter.GetProperty("release").GetProperty("id").GetGuid(), execution, true));
    }

    /// <summary>R40, R41: the same again writes nothing, another replaces it, a withdrawal ends it, and every release is kept.</summary>
    [Test]
    public async Task AReleaseIsReplaced_AndWithdrawn_AndNeverDeleted()
    {
        var world = await CreateAsync();
        var (first, second, december) = (
            await FundUpdateReportHttp.PrintAsync(world), await FundUpdateReportHttp.PrintAsync(world), await FundUpdateReportHttp.PrintAsync(world, December));

        await ReleaseAsync(world, December, december);
        await ReleaseAsync(world, March, first);
        await ReleaseAsync(world, March, first);
        (await HistoryAsync(world, March)).ShouldBe([(first, true, false, null)]);

        await ReleaseAsync(world, March, second);
        (await HistoryAsync(world, March)).ShouldBe([(second, true, false, null), (first, false, true, null)]);
        (await ReleasedAsync(world.Fund.Adviser, world.FundId)).ShouldBe([March, December]);

        (await WithdrawAsync(world.Admin, world.FundId, March, new { reason = " The description named the wrong objective. " })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        (await HistoryAsync(world, March)).ShouldBe([(second, false, false, "The description named the wrong objective."), (first, false, true, null)]);
        (await ReleasedAsync(world.Fund.Customer, world.FundId)).ShouldBe([December]);
        (await GetAsync(world.Fund.Customer, ReleasedPath(world.FundId, $"/{March}/download"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LatestAsync(world)).ShouldBe(December);
        await FundHttp.ShouldRefuseAsync(
            await WithdrawAsync(world.Admin, world.FundId, March, new { reason = "Again." }), "", "No fund update of this quarter is released.");

        await ReleaseAsync(world, March, first);
        (await HistoryAsync(world, March)).Select(row => (row.Execution, row.Current)).ShouldBe([(first, true), (second, false), (first, false)]);
    }

    /// <summary>R40, §8.2: only a finished Fund Update of the fund and the quarter is released.</summary>
    [Test]
    public async Task AnotherExecution_IsRefused()
    {
        var world = await CreateAsync();
        var printed = await FundUpdateReportHttp.PrintAsync(world);
        var waiting = await FundUpdateReportHttp.QueueAsync(world);

        foreach (var body in new object[] { new { }, new { executionId = Guid.NewGuid() }, new { executionId = waiting } })
        {
            await FundHttp.ShouldRefuseAsync(await ReleaseAsync(world.Admin, world.FundId, March, body), "ExecutionId", NotTheExecution);
        }

        await FundHttp.ShouldRefuseAsync(
            await ReleaseAsync(world.Admin, world.FundId, December, new { executionId = printed }), "ExecutionId", NotTheExecution);
        await world.InFundAsync($"""
            UPDATE [ReportExecutions] SET [ReportId] = (SELECT [Id] FROM [Reports] WHERE [Code] = 'fund-tax-return-report') WHERE [PublicId] = '{printed}';
            """);
        await FundHttp.ShouldRefuseAsync(
            await ReleaseAsync(world.Admin, world.FundId, March, new { executionId = printed }), "ExecutionId", NotTheExecution);
        (await HistoryAsync(world, March)).ShouldBeEmpty();
    }

    [Test]
    public async Task AWriteOutsideItsShape_IsRefused()
    {
        var world = await CreateAsync();
        var release = new { executionId = Guid.NewGuid() };

        foreach (var day in new[] { "2000-03-30", "1998-12-31", $"{DateTime.UtcNow.Year + 1}-12-31" })
        {
            (await ReleaseAsync(world.Admin, world.FundId, day, release)).StatusCode.ShouldBe(HttpStatusCode.NotFound, day);
            (await WithdrawAsync(world.Admin, world.FundId, day, new { reason = "A reason." })).StatusCode.ShouldBe(HttpStatusCode.NotFound, day);
            (await GetAsync(world.Admin, ReleasedPath(world.FundId, $"/{day}/download"))).StatusCode.ShouldBe(HttpStatusCode.NotFound, day);
        }

        const string notADay = "QuarterEnd must be a date as yyyy-MM-dd.";
        await FundHttp.ShouldRefuseAsync(await ReleaseAsync(world.Admin, world.FundId, "soon", release), "QuarterEnd", notADay);
        await FundHttp.ShouldRefuseAsync(await WithdrawAsync(world.Admin, world.FundId, "soon", new { reason = "A reason." }), "QuarterEnd", notADay);
        (await GetAsync(world.Admin, ReleasedPath(world.FundId, "/soon/download"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreach (var reason in new[] { null, "  ", new string('x', 501) })
        {
            await FundHttp.ShouldRefuseAsync(
                await WithdrawAsync(world.Admin, world.FundId, March, new { reason }), "Reason", "Reason must be 1 to 500 characters.");
        }

        var tenantId = world.Fund.Tenant.PublicId;
        foreach (var response in new[]
                 {
                     await ReleaseAsync(world.Admin, world.FundId, March, new { executionId = Guid.NewGuid(), tenantId }),
                     await WithdrawAsync(world.Admin, world.FundId, March, new { reason = "A reason.", tenantId }),
                     await GetAsync(world.Fund.Customer, ReleasedPath(world.FundId, $"?tenantId={tenantId}")),
                     await GetAsync(world.Fund.Customer, ReleasedPath(world.FundId, $"/{March}/download?tenantId={tenantId}"))
                 })
        {
            (await Custody.CustodialHttp.ErrorsAsync(response)).Keys.ShouldBe(["TenantId"]);
        }
    }

    /// <summary>R1, R42: who may write and read, and that a firm sees its own funds only.</summary>
    [Test]
    public async Task OthersAreKeptOut()
    {
        var world = await CreateAsync();
        var execution = await FundUpdateReportHttp.PrintAsync(world);
        await ReleaseAsync(world, March, execution);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await FundUnitHttp.SetUpAsync(south.Admin, south.FundId);

        foreach (var (token, expected) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Fund.Adviser, HttpStatusCode.Forbidden), (world.Fund.Customer, HttpStatusCode.Forbidden),
                     (world.Fund.Officer, HttpStatusCode.Forbidden), (world.Fund.System, HttpStatusCode.Forbidden), (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await ReleaseAsync(token, world.FundId, March, new { executionId = execution })).StatusCode.ShouldBe(expected);
            (await WithdrawAsync(token, world.FundId, March, new { reason = "A reason." })).StatusCode.ShouldBe(expected);
        }

        foreach (var path in new[] { ReleasedPath(world.FundId), ReleasedPath(world.FundId, $"/{March}/download") })
        {
            foreach (var (token, expected) in new[]
                     {
                         (null, HttpStatusCode.Unauthorized), (world.Fund.System, HttpStatusCode.Forbidden), (south.Admin, HttpStatusCode.NotFound),
                         (south.Adviser, HttpStatusCode.NotFound), (south.Officer, HttpStatusCode.NotFound), (south.Customer, HttpStatusCode.NotFound)
                     })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(expected, path);
            }
        }

        (await ReleasedAsync(south.Customer, south.FundId)).ShouldBeEmpty();
        (await HistoryAsync(world, March)).ShouldBe([(execution, true, false, null)]);
    }

    /// <summary>R40, R42: a Closed fund keeps its updates, and a fund with no unit has none to read.</summary>
    [Test]
    public async Task AClosedFund_IsServed_AndAFundWithNoUnitIsNot()
    {
        var world = await CreateAsync();
        var execution = await FundUpdateReportHttp.PrintAsync(world);
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ReleaseAsync(world, March, execution);

        (await ReleasedAsync(world.Fund.Customer, world.FundId)).ShouldBe([March]);
        (await GetAsync(world.Fund.Customer, ReleasedPath(world.FundId, $"/{March}/download"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await WithdrawAsync(world.Admin, world.FundId, March, new { reason = "A reason." })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var bare = await FundHttp.OpenAsync(world.Admin, "Fund with no unit");
        foreach (var path in new[] { ReleasedPath(bare), ReleasedPath(bare, $"/{March}/download"), ReleasedPath(Guid.NewGuid()) })
        {
            (await GetAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }
    }
}
