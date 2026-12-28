using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R33 to R39 (docs/features/fund-tax-statements.md): the three files of §1.1 six years early, and the record
/// of each one made.</summary>
[Parallelizable]
public class InlandRevenueFileTests : TestBase
{
    private static string FilesPath(Guid fundId, string query = "") => $"{FundHttp.Path}/{fundId}/inland-revenue-files{query}";

    private static Task<HttpResponseMessage> MakeAsync(string? token, Guid fundId, object body) =>
        TenantHttp.Send(HttpMethod.Post, FilesPath(fundId), token, body);

    private static async Task<(string Name, byte[] Content)> MadeAsync(string token, Guid fundId, object body)
    {
        var response = await MakeAsync(token, fundId, body);
        var content = await response.Content.ReadAsByteArrayAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, Encoding.UTF8.GetString(content));
        response.Content.Headers.ContentType!.ToString().ShouldBe("text/csv; charset=us-ascii");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        return (response.Content.Headers.ContentDisposition.FileName!, content);
    }

    private static async Task ShouldRefuseAsync(string token, Guid fundId, object body, string field, string message)
    {
        var response = await MakeAsync(token, fundId, body);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await CustodialHttp.ErrorsAsync(response);
        (errors.Keys.Single(), errors.Values.Single().Single()).ShouldBe((field, message));
    }

    private static Task<List<InlandRevenueFile>> RecordsAsync() =>
        FundIncomeDb.InDbAsync(db => db.InlandRevenueFiles.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id).ToListAsync());

    [Test]
    public async Task TheThreeFilesOfTheYear_AreMade_AndEachIsRecorded()
    {
        var world = await (await FundTaxWorld.YearAsync()).NameAsync();
        var quarter = (await world.QuartersAsync())[1];

        var (returnName, returned) = await MadeAsync(world.Admin, world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = quarter.PublicId });
        var (yearName, year) = await MadeAsync(world.Admin, world.FundId, new { kind = "AnnualReconciliation", taxYear = 2022 });
        var (certificatesName, certificates) = await MadeAsync(world.Admin, world.FundId, new { kind = "InvestorCertificates", taxYear = 2022 });

        (returnName, yearName, certificatesName).ShouldBe(("IR852-NBF-20220331.csv", "IR853-NBF-20220331.csv", "IR854-NBF-20220331.csv"));
        Encoding.ASCII.GetString(returned).ShouldBe(
            "IR852,0003,North Balanced Fund,049091850,20220331,1040102.36,10513.42,2513.42,8000.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,800.12,0.00,1200.58,0.00,0.00,0.00,5999.30,0.00,389.90,0.00,389.90,875.98,0.00,539.99,0.00\n");
        Encoding.ASCII.GetString(year).ShouldBe(
            "IR853,0004,North Balanced Fund,049091850,20220331,5,12500.00,2025.62,510.43,915.00,-9.87,170.00,2006.12,140.01,0.00,158.01,0.00,0.00\n");
        var text = Encoding.ASCII.GetString(certificates);
        var lines = text.TrimEnd('\n').Split('\n');
        text.ShouldEndWith("\n");
        lines.Length.ShouldBe(5);
        lines.Select(line => line.Split(',')[8]).ShouldBeInOrder(SortDirection.Ascending, StringComparer.Ordinal);
        lines.ShouldContain(
            $"PIEC,IR854,0005,North Balanced Fund,049091850,20220331,Bo Example,049098576,{await FundTaxDb.ReferenceAsync(world.B.AccountId)},28.00,Y,2915.38,570.08,150.16,915.00,-9.87,170.00,0.00,0.00,0.00,0.00,0.00,0.00,19870722,12 Sample Road Tauranga 3110,NZ,{world.B.Customer.Email},,0,0.00");
        lines.ShouldContain(
            $"PIEC,IR854,0005,North Balanced Fund,049091850,20220331,Delta Example Limited,000000000,{await FundTaxDb.ReferenceAsync(world.D.AccountId)},0.00,N,1166.12,0.00,0.00,0.00,0.00,0.00,1166.12,140.01,0.00,88.01,0.00,0.00,,4 Sample Quay Wellington 6011,NZ,{world.D.Customer.Email},,0,0.00");
        lines.ShouldContain(
            $"PIEC,IR854,0005,North Balanced Fund,049091850,20220331,Eli Example,000000000,{await FundTaxDb.ReferenceAsync(world.E.AccountId)},0.00,N,840.00,0.00,0.00,0.00,0.00,0.00,840.00,0.00,0.00,70.00,0.00,0.00,19680121,15 Sample Street Nelson 7010,NZ,{world.E.Customer.Email},,0,0.00");

        // R39: a row for each, the newest first, with what was sent and by whom.
        var page = await FundChargeHttp.GetAsync(world.Admin, FilesPath(world.FundId));
        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var items = Items(page);
        Fields(items[0]).ShouldBe(["id", "kind", "taxYear", "quarter", "periodEnd", "lines", "investorNumbersMissing", "sha256", "madeBy", "madeAt"]);
        items.Select(item => (FundHttp.Text(item, "kind"), item.GetProperty("taxYear").GetInt32(), Number(item, "quarter"), FundHttp.Text(item, "periodEnd"),
                item.GetProperty("lines").GetInt32(), item.GetProperty("investorNumbersMissing").GetInt32(), FundHttp.Text(item, "sha256")))
            .ShouldBe(
            [
                ("InvestorCertificates", 2022, null, "2022-03-31", 5, 2, Convert.ToHexStringLower(SHA256.HashData(certificates))),
                ("AnnualReconciliation", 2022, null, "2022-03-31", 1, 0, Convert.ToHexStringLower(SHA256.HashData(year))),
                ("PeriodicReturn", 2022, 4m, "2022-03-31", 1, 0, Convert.ToHexStringLower(SHA256.HashData(returned)))
            ]);
        FundHttp.Text(items[0].GetProperty("madeBy"), "name").ShouldBe("Tess Admin");
        items[0].GetProperty("madeAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        async Task ShouldListAsync(string query, params string[] kinds) =>
            Items(await FundChargeHttp.GetAsync(world.Fund.Officer, FilesPath(world.FundId, query))).Select(item => FundHttp.Text(item, "kind")).ShouldBe(kinds, query);
        await ShouldListAsync("?kind=PeriodicReturn", "PeriodicReturn");
        await ShouldListAsync("?kind=periodicReturn,AnnualReconciliation", "AnnualReconciliation", "PeriodicReturn");
        await ShouldListAsync("?taxYear=2021");
        await ShouldListAsync("?taxYear=2022&pageSize=1&page=2", "AnnualReconciliation");

        // A file made again has the same bytes and a row of its own.
        (await MadeAsync(world.Admin, world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = quarter.PublicId })).Content.ShouldBe(returned);
        (await RecordsAsync()).Count.ShouldBe(4);

        // R33: the fund has no number any more.
        await FundTaxDb.SetFundIrdNumberAsync(world.FundId, null);
        foreach (var body in new object[] { new { kind = "PeriodicReturn", fundTaxQuarterId = quarter.PublicId }, new { kind = "InvestorCertificates", taxYear = 2022 } })
            await ShouldRefuseAsync(world.Admin, world.FundId, body, "", "Set the IRD number of the fund first.");
        (await RecordsAsync()).Count.ShouldBe(4);
    }

    /// <summary>R1, R33: who makes a file, and what is refused. Nothing refused is recorded.</summary>
    [Test]
    public async Task AFile_IsMadeByATenantAdmin_OfWhatIsApplied()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await FundTaxDb.SetFundIrdNumberAsync(world.FundId, "49091850");
        var quarterId = (await world.QuartersAsync()).ShouldHaveSingleItem().PublicId;
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var body = new { kind = "AnnualReconciliation", taxYear = 2022 };

        await ShouldRefuseAsync(
            world.Admin, world.FundId, new { kind = "IR852", taxYear = 2022 }, "Kind",
            "Kind must be one of PeriodicReturn, AnnualReconciliation, InvestorCertificates.");
        await ShouldRefuseAsync(world.Admin, world.FundId, new { kind = "PeriodicReturn" }, "FundTaxQuarterId", "FundTaxQuarterId is required for a periodic return.");
        await ShouldRefuseAsync(
            world.Admin, world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = quarterId, taxYear = 2022 }, "TaxYear",
            "TaxYear is for a file of a tax year.");
        await ShouldRefuseAsync(world.Admin, world.FundId, new { kind = "InvestorCertificates" }, "TaxYear", "TaxYear is required for a file of a tax year.");
        await ShouldRefuseAsync(
            world.Admin, world.FundId, new { kind = "InvestorCertificates", taxYear = 2022, fundTaxQuarterId = quarterId }, "FundTaxQuarterId",
            "FundTaxQuarterId is for a periodic return.");
        await ShouldRefuseAsync(
            world.Admin, world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = quarterId }, "", "This quarter is not applied.");
        foreach (var taxYear in new[] { 2022, 2020 })
        {
            await ShouldRefuseAsync(
                world.Admin, world.FundId, new { kind = "AnnualReconciliation", taxYear }, "",
                $"The tax of this fund for tax year {taxYear} is not applied through 31 March {taxYear} yet.");
        }

        (await MakeAsync(null, world.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { world.Fund.Officer, world.Fund.System, world.Fund.Adviser, world.Fund.Customer })
            (await MakeAsync(token, world.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MakeAsync(south.Admin, world.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreach (var id in new[] { Guid.NewGuid(), quarterId })
            (await MakeAsync(id == quarterId ? south.Admin : world.Admin, id == quarterId ? south.FundId : world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = id }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The list, by role.
        foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
            (await FundChargeHttp.GetAsync(token, FilesPath(world.FundId))).GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await TenantHttp.Send(HttpMethod.Get, FilesPath(world.FundId), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
            (await TenantHttp.Send(HttpMethod.Get, FilesPath(world.FundId), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Get, FilesPath(world.FundId), south.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreach (var query in new[] { "?kind=IR852", "?taxYear=x", "?pageSize=101", "?page=0" })
            (await TenantHttp.Send(HttpMethod.Get, FilesPath(world.FundId, query), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.BadRequest, query);
        (await RecordsAsync()).ShouldBeEmpty();

        // R33: quarter 3, once it is applied. The value of the assets is that of its last day.
        await world.RiseAsync();
        await world.RunAsync(FundTaxWorld.Monday);
        var (name, content) = await MadeAsync(world.Admin, world.FundId, new { kind = "PeriodicReturn", fundTaxQuarterId = quarterId });
        name.ShouldBe("IR852-NBF-20211231.csv");
        Encoding.ASCII.GetString(content).ShouldStartWith("IR852,0003,North Balanced Fund,049091850,20211231,1000000.00,4500.00,0.00,4500.00,");
        (await RecordsAsync()).ShouldHaveSingleItem().FundTaxQuarterId.ShouldNotBeNull();
    }
}
