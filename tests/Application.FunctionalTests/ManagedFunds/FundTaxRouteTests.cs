using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R1 and R38 to R43 (docs/features/fund-tax.md): the reads of the tax of a fund, by role, with their
/// filters.</summary>
[Parallelizable]
public class FundTaxRouteTests : TestBase
{
    private static Task<HttpResponseMessage> SendAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static async Task ShouldRefuseAsync(string token, string path, string field, string? message = null)
    {
        var response = await SendAsync(token, path);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, path);
        var errors = await CustodialHttp.ErrorsAsync(response);
        errors.Keys.ToList().ShouldBe([field], customMessage: path);
        if (message is not null)
        {
            errors[field].ShouldBe([message]);
        }
    }

    /// <summary>R1: the three roles that read a fund read its tax; an Adviser and a Customer do not, and another Tenant finds
    /// nothing.</summary>
    [Test]
    public async Task TheAttributions_AreReadByRole()
    {
        var world = await FundTaxWorld.CreateAsync();
        await world.RunAsync(Friday);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");

        foreach (var rest in new[] { "", "/2021-12-31", "/2021-12-31/lines" })
        {
            var path = AttributionsPath(world.FundId, rest);
            foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
            {
                (await SendAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            }

            (await SendAsync(null, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            (await SendAsync(world.Fund.Adviser, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(south.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            (await SendAsync(world.Admin, AttributionsPath(Guid.NewGuid(), rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            await ShouldRefuseAsync(world.Admin, $"{path}?tenantId={world.Fund.Tenant.PublicId}", "TenantId", "TenantId cannot be set.");
        }

        (await SendAsync(south.Admin, AttributionsPath(south.FundId, "/2021-12-31"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheAttributions_AreListedNewestFirst_WithTheirFilters()
    {
        var world = await FundTaxWorld.CreateAsync(complete: false);
        (await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId))).GetProperty("totalCount").GetInt32().ShouldBe(0);
        await world.RunAsync(Friday);

        var list = await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId));

        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32()).ShouldBe((1, 20, 3));
        var items = Items(list);
        Fields(items[0]).ShouldBe(
        [
            "date", "taxYear", "unitsOnIssue", "taxableAmount", "attributedAmount", "unattributedAmount", "imputationCredits", "foreignTaxCredits",
            "lineCount", "complete"
        ]);
        (FundHttp.Text(items[0], "date"), Number(items[0], "unitsOnIssue"), Number(items[0], "attributedAmount"), Number(items[0], "foreignTaxCredits"),
            items[0].GetProperty("lineCount").GetInt32()).ShouldBe(("2021-12-31", 800_000m, 300m, 400m, 4));

        async Task ShouldListAsync(string query, int totalCount, params string[] days)
        {
            var page = await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId, query));
            Items(page).Select(item => FundHttp.Text(item, "date")).ShouldBe(days, query);
            page.GetProperty("totalCount").GetInt32().ShouldBe(totalCount, query);
        }

        await ShouldListAsync("?from=2021-12-30", 2, "2021-12-31", "2021-12-30");
        await ShouldListAsync("?from=2021-12-29&to=2021-12-30", 2, "2021-12-30", "2021-12-29");
        await ShouldListAsync("?complete=false", 1, "2021-12-30");
        await ShouldListAsync("?complete=true&pageSize=1", 2, "2021-12-31");
        await ShouldListAsync("?taxYear=2022&page=2&pageSize=2", 3, "2021-12-29");
        await ShouldListAsync("?taxYear=2021", 0);
        foreach (var (rest, field, message) in new[]
                 {
                     ("?from=2021-02-30", "From", "From must be a date as yyyy-MM-dd."), ("?to=x", "To", "To must be a date as yyyy-MM-dd."),
                     ("?from=2021-12-31&to=2021-12-30", "From", "From must not be after To."),
                     ("?taxYear=x", "TaxYear", "TaxYear must be a whole number."), ("?complete=yes", "Complete", "Complete must be true or false."),
                     ("?pageSize=101", "PageSize", null), ("?page=0", "Page", null), ("/yesterday", "Date", "Date must be a date as yyyy-MM-dd."),
                     ("/2021-02-30/lines", "Date", "Date must be a date as yyyy-MM-dd."), ("/2021-12-31/lines?page=0", "Page", null)
                 })
        {
            await ShouldRefuseAsync(world.Admin, AttributionsPath(world.FundId, rest), field, message);
        }
    }

    /// <summary>§8.1: the attribution of the Friday and its lines.</summary>
    [Test]
    public async Task TheAttributionOfADay_HasItsLines_ByCustomer()
    {
        var world = await FundTaxWorld.CreateAsync();
        var run = await world.RunAsync(Friday);

        var item = await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId, "/2021-12-31"));

        Fields(item).ShouldBe(
        [
            "managedFundId", "date", "fundIncomeDate", "taxYear", "unitsOnIssue", "taxableAmount", "attributedAmount", "unattributedAmount",
            "imputationCredits", "foreignTaxCredits", "lineCount", "complete", "runId", "attributedAt"
        ]);
        (item.GetProperty("managedFundId").GetGuid(), FundHttp.Text(item, "date"), FundHttp.Text(item, "fundIncomeDate"), item.GetProperty("runId").GetGuid())
            .ShouldBe((world.FundId, "2021-12-31", "2021-12-31", run.PublicId));
        (item.GetProperty("taxYear").GetInt32(), item.GetProperty("complete").GetBoolean(), Number(item, "unattributedAmount")).ShouldBe((2022, true, 0m));

        var page = await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId, "/2021-12-31/lines"));
        page.GetProperty("totalCount").GetInt32().ShouldBe(4);
        var lines = Items(page);
        lines.Select(line => FundHttp.Text(line, "customerName")).ShouldBe(["Cara Holder", "Dale Holder", "Ned North", "Olga Other"]);
        Fields(lines[0]).ShouldBe(["accountId", "accountName", "customerId", "customerName", "units", "amount", "imputationCredit", "foreignTaxCredit"]);
        (lines[0].GetProperty("accountId").GetGuid(), FundHttp.Text(lines[0], "accountName"), lines[0].GetProperty("customerId").GetGuid())
            .ShouldBe((world.C.AccountId, "C NZD", world.C.Customer.PublicId));
        (Number(lines[0], "units"), Number(lines[0], "amount"), Number(lines[0], "imputationCredit"), Number(lines[0], "foreignTaxCredit"))
            .ShouldBe((120_000m, 45m, 0m, 60m));

        var one = Items(await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId, $"/2021-12-31/lines?accountId={world.D.AccountId}")));
        Number(one.ShouldHaveSingleItem(), "amount").ShouldBe(30m);
        var second = await FundChargeHttp.GetAsync(world.Admin, AttributionsPath(world.FundId, "/2021-12-31/lines?page=2&pageSize=3"));
        (Items(second).Count, second.GetProperty("totalCount").GetInt32()).ShouldBe((1, 4));
        foreach (var rest in new[] { "/2022-01-01", "/2022-01-01/lines" })
        {
            (await SendAsync(world.Admin, AttributionsPath(world.FundId, rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    // --- The quarters (R40) ---

    [Test]
    public async Task TheQuarters_AreReadByRole_AndReleasedByATenantAdmin()
    {
        var world = await FundTaxWorld.WorkedOutAsync(complete: false);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var id = (await world.QuartersAsync()).ShouldHaveSingleItem().PublicId;

        foreach (var rest in new[] { "", $"/{id}", $"/{id}/lines" })
        {
            var path = QuartersPath(world.FundId, rest);
            foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
            {
                (await SendAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            }

            (await SendAsync(null, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            (await SendAsync(world.Fund.Adviser, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(south.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            await ShouldRefuseAsync(world.Admin, $"{path}?tenantId={world.Fund.Tenant.PublicId}", "TenantId", "TenantId cannot be set.");
        }

        // Another fund of the caller's own Tenant does not have the quarter either.
        foreach (var rest in new[] { $"/{id}", $"/{id}/lines" })
        {
            (await SendAsync(south.Admin, QuartersPath(south.FundId, rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, rest);
        }

        var body = new { reason = "Why", rowVersion = "AAAAAAAAAAE=" };
        foreach (var (token, status) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Fund.Adviser, HttpStatusCode.Forbidden), (world.Fund.Customer, HttpStatusCode.Forbidden),
                     (world.Fund.Officer, HttpStatusCode.Forbidden), (world.Fund.System, HttpStatusCode.Forbidden), (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await ReleaseAsync(token, world.FundId, id, body)).StatusCode.ShouldBe(status);
        }

        (await ReleaseAsync(world.Admin, world.FundId, Guid.NewGuid(), body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheQuarters_AreListed_WithTheDaysTheActNames()
    {
        var world = await FundTaxWorld.WorkedOutAsync();

        var item = Items(await FundChargeHttp.GetAsync(world.Admin, QuartersPath(world.FundId))).ShouldHaveSingleItem();

        Fields(item).ShouldBe(
        [
            "id", "taxYear", "quarter", "from", "to", "status", "complete", "lineCount", "attributedAmount", "taxPayable", "appliedDay", "paymentStatus",
            "paymentDueOn", "adjustmentDueOn"
        ]);
        (item.GetProperty("taxYear").GetInt32(), item.GetProperty("quarter").GetInt32(), FundHttp.Text(item, "from"), FundHttp.Text(item, "to"))
            .ShouldBe((2022, 3, "2021-12-29", "2021-12-31"));
        (FundHttp.Text(item, "status"), item.GetProperty("complete").GetBoolean(), item.GetProperty("lineCount").GetInt32(), Number(item, "attributedAmount"))
            .ShouldBe(("Ready", true, 5, 4_500m));
        (Number(item, "taxPayable"), FundHttp.Text(item, "appliedDay"), FundHttp.Text(item, "paymentStatus")).ShouldBe((null, null, "None"));
        (FundHttp.Text(item, "paymentDueOn"), FundHttp.Text(item, "adjustmentDueOn")).ShouldBe(("2022-01-31", "2022-02-28"));

        foreach (var (query, count) in new[]
                 {
                     ("?status=Ready", 1), ("?status=held,ready", 1), ("?status=Applied", 0), ("?taxYear=2022", 1), ("?taxYear=2021", 0), ("?open=true", 1),
                     ("?page=2", 0)
                 })
        {
            Items(await FundChargeHttp.GetAsync(world.Admin, QuartersPath(world.FundId, query))).Count.ShouldBe(count, query);
        }

        await ShouldRefuseAsync(
            world.Admin, QuartersPath(world.FundId, "?status=Paid"), "Status", "Status must be one or more of Held, Ready, Applied, comma-separated.");
        await ShouldRefuseAsync(world.Admin, QuartersPath(world.FundId, "?taxYear=x"), "TaxYear", "TaxYear must be a whole number.");
        await ShouldRefuseAsync(world.Admin, QuartersPath(world.FundId, "?pageSize=101"), "PageSize");
    }

    /// <summary>§8.1, before the quarter is applied: the sums are there, and nothing of the outcome is.</summary>
    [Test]
    public async Task AQuarterThatIsNotApplied_HasItsSums_AndItsLinesHaveNoOutcome()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var stored = (await world.QuartersAsync()).ShouldHaveSingleItem();

        var item = await QuarterAsync(world.Admin, world.FundId, stored.PublicId);

        Fields(item).ShouldBe(
        [
            "id", "managedFundId", "taxYear", "quarter", "from", "to", "status", "complete", "incompleteDays", "release", "currency", "lineCount",
            "attributedAmount", "totals", "taxPayable", "appliedDay", "price", "appliedAt", "paymentStatus", "paymentDueOn", "adjustmentDueOn", "payment",
            "workedOutAt", "allowed", "rowVersion"
        ]);
        (item.GetProperty("managedFundId").GetGuid(), FundHttp.Text(item, "currency"), FundHttp.Text(item, "rowVersion"))
            .ShouldBe((world.FundId, "NZD", Convert.ToBase64String(stored.RowVersion)));
        var totals = item.GetProperty("totals");
        Fields(totals).ShouldBe(
        [
            "zeroRated", "exited", "unitsCancelledLines", "unitsIssuedLines", "nothingToAdjust", "unitsCancelled", "unitsIssued", "tax",
            "foreignTaxCreditsUsed", "imputationCreditsUsed"
        ]);
        (Number(totals, "zeroRated"), Number(totals, "unitsCancelled"), Number(totals, "tax"), Number(totals, "foreignTaxCreditsUsed"),
            Number(totals, "imputationCreditsUsed")).ShouldBe((null, null, 965.38m, 357.65m, 322m));
        var payment = item.GetProperty("payment");
        (FundHttp.Text(payment, "status"), Number(payment, "amount"), FundHttp.Text(payment, "direction")).ShouldBe(("None", null, null));

        var lines = await LinesAsync(world.Admin, world.FundId, stored.PublicId);
        lines.Select(line => FundHttp.Text(line, "customerName")).ShouldBe(["Cara Holder", "Dale Holder", "Evan Holder", "Ned North", "Olga Other"]);
        Fields(lines[0]).ShouldBe(
        [
            "id", "accountId", "accountName", "customerId", "customerName", "attributedAmount", "ratePercent", "rateBasis", "investorRateNoticeId", "tax",
            "foreignTaxCredits", "foreignTaxCreditsBroughtForward", "foreignTaxCreditsUsed", "foreignTaxCreditsCarriedForward",
            "foreignTaxCreditsForfeited", "imputationCredits", "imputationCreditsUsed", "netTax", "outcome", "appliedRatePercent", "price", "heldBefore",
            "units", "amount", "transactionId", "appliedAt"
        ]);
        var c = lines[0];
        (c.GetProperty("accountId").GetGuid(), Number(c, "ratePercent"), FundHttp.Text(c, "rateBasis"), Number(c, "tax"), Number(c, "netTax"))
            .ShouldBe((world.C.AccountId, 10.5m, "Notified", 57.65m, -42m));
        FundHttp.Text(c, "investorRateNoticeId").ShouldNotBeNull();
        foreach (var field in new[] { "outcome", "appliedRatePercent", "price", "heldBefore", "units", "amount", "transactionId", "appliedAt" })
        {
            lines.ShouldAllBe(line => line.GetProperty(field).ValueKind == JsonValueKind.Null, field);
        }

        async Task<List<string?>> NamesAsync(string query) =>
            (await LinesAsync(world.Admin, world.FundId, stored.PublicId, query)).Select(line => FundHttp.Text(line, "customerName")).ToList();

        (await NamesAsync($"?accountId={world.D.AccountId}")).ShouldBe(["Dale Holder"]);
        (await NamesAsync("?basis=NotNotified")).ShouldBe(["Evan Holder"]);
        (await NamesAsync("?basis=notnotified,Notified&pageSize=2&page=3")).ShouldBe(["Olga Other"]);
        (await NamesAsync("?outcome=Exited")).ShouldBeEmpty();
        await ShouldRefuseAsync(world.Admin, LinesPath(world.FundId, stored.PublicId, "?basis=x"), "Basis");
        await ShouldRefuseAsync(world.Admin, LinesPath(world.FundId, stored.PublicId, "?outcome=x"), "Outcome");
    }
}
