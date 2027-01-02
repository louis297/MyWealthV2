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
            "outstanding", "paymentDueOn", "adjustmentDueOn", "rowVersion"
        ]);
        (item.GetProperty("taxYear").GetInt32(), item.GetProperty("quarter").GetInt32(), FundHttp.Text(item, "from"), FundHttp.Text(item, "to"))
            .ShouldBe((2022, 3, "2021-12-29", "2021-12-31"));
        (FundHttp.Text(item, "status"), item.GetProperty("complete").GetBoolean(), item.GetProperty("lineCount").GetInt32(), Number(item, "attributedAmount"))
            .ShouldBe(("Ready", true, 5, 4_500m));
        (Number(item, "taxPayable"), FundHttp.Text(item, "appliedDay"), FundHttp.Text(item, "paymentStatus"), Number(item, "outstanding"))
            .ShouldBe((null, null, "None", null));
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
        Fields(payment).ShouldBe(["status", "amount", "direction", "outstanding", "recordedAt", "records"]);
        (FundHttp.Text(payment, "status"), Number(payment, "amount"), FundHttp.Text(payment, "direction"), Number(payment, "outstanding"))
            .ShouldBe(("None", null, null, null));
        payment.GetProperty("records").GetArrayLength().ShouldBe(0);

        var lines = await LinesAsync(world.Admin, world.FundId, stored.PublicId);
        lines.Select(line => FundHttp.Text(line, "customerName")).ShouldBe(["Cara Holder", "Dale Holder", "Evan Holder", "Ned North", "Olga Other"]);
        Fields(lines[0]).ShouldBe(
        [
            "id", "accountId", "accountName", "customerId", "customerName", "attributedAmount", "ratePercent", "rateBasis", "investorRateNoticeId", "tax",
            "foreignTaxCredits", "foreignTaxCreditsBroughtForward", "foreignTaxCreditsUsed", "foreignTaxCreditsCarriedForward",
            "foreignTaxCreditsForfeited", "imputationCredits", "imputationCreditsUsed", "netTax", "outcome", "appliedRatePercent", "price", "heldBefore",
            "units", "amount", "transactionId", "appliedAt", "documents"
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

    // --- The unit holders, the lines of an account and the fields (R8, R38, R41, R42) ---

    [Test]
    public async Task TheUnitHolders_AreListedWithTheirRate_AndWhoseIrdNumberIsOverdue()
    {
        var world = await FundTaxWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        await FundTaxDb.SaveProfileAsync(world.D.Customer, irdNumberHeld: false);
        var path = $"{FundHttp.Path}/{world.FundId}/unit-holder-tax-details";
        foreach (var (token, status) in new[]
                 {
                     (world.Admin, HttpStatusCode.OK), (world.Fund.Officer, HttpStatusCode.OK), (world.Fund.System, HttpStatusCode.OK),
                     (null, HttpStatusCode.Unauthorized), (world.Fund.Adviser, HttpStatusCode.Forbidden), (world.Fund.Customer, HttpStatusCode.Forbidden),
                     (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await SendAsync(token, path)).StatusCode.ShouldBe(status);
        }

        var items = Items(await FundChargeHttp.GetAsync(world.Admin, path));

        items.Select(item => FundHttp.Text(item, "customerName")).ShouldBe(["Cara Holder", "Dale Holder", "Ned North", "Olga Other"]);
        Fields(items[0]).ShouldBe(
        [
            "accountId", "accountName", "customerId", "customerName", "kindOfHolder", "units", "taxResidency", "irdNumberHeld", "becameUnitHolderOn",
            "irdNumberDueBy", "irdNumberOverdue", "investorRate", "fundTaxRate", "rateNotifiedInTaxYear", "rateLastNotifiedOn", "irdNumberStored"
        ]);
        var (c, d) = (items[0], items[1]);
        (c.GetProperty("accountId").GetGuid(), Number(c, "units"), FundHttp.Text(c, "kindOfHolder"), FundHttp.Text(c, "taxResidency"))
            .ShouldBe((world.C.AccountId, 120_000m, "Individual", "NewZealand"));
        (FundHttp.Text(c, "becameUnitHolderOn"), FundHttp.Text(c, "irdNumberDueBy"), c.GetProperty("irdNumberOverdue").GetBoolean())
            .ShouldBe(("2021-12-28", "2022-02-08", false));
        (Number(c.GetProperty("investorRate"), "ratePercent"), FundHttp.Text(c.GetProperty("investorRate"), "notifiedOn"),
            Number(c.GetProperty("fundTaxRate"), "ratePercent"), FundHttp.Text(c.GetProperty("fundTaxRate"), "basis"))
            .ShouldBe((10.5m, "2021-12-30", 10.5m, "Notified"));
        (d.GetProperty("irdNumberOverdue").GetBoolean(), Number(d.GetProperty("fundTaxRate"), "ratePercent"), FundHttp.Text(d.GetProperty("fundTaxRate"), "basis"))
            .ShouldBe((true, 28m, "NoIrdNumber"));

        foreach (var (query, count, total) in new[]
                 {
                     ("?basis=notified", 3, 3), ("?basis=Notified,NoIrdNumber", 4, 4), ("?basis=NonResident", 0, 0), ("?irdNumberOverdue=true", 1, 1),
                     ("?irdNumberOverdue=false&pageSize=2", 2, 3), ("?page=2&pageSize=3", 1, 4)
                 })
        {
            var page = await FundChargeHttp.GetAsync(world.Admin, path + query);
            (Items(page).Count, page.GetProperty("totalCount").GetInt32()).ShouldBe((count, total), query);
        }

        await ShouldRefuseAsync(world.Admin, $"{path}?basis=x", "Basis");
        await ShouldRefuseAsync(world.Admin, $"{path}?irdNumberOverdue=x", "IrdNumberOverdue", "IrdNumberOverdue must be true or false.");
        await ShouldRefuseAsync(world.Admin, $"{path}?tenantId={world.Fund.Tenant.PublicId}", "TenantId", "TenantId cannot be set.");
        var none = await FundChargeHttp.GetAsync(south.Admin, $"{FundHttp.Path}/{south.FundId}/unit-holder-tax-details");
        none.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    /// <summary>R41: what an Adviser and a Customer read of the tax of a fund.</summary>
    [Test]
    public async Task TheLinesOfAnAccount_AreReadByWhoeverReadsTheAccount_OnceTheQuarterIsApplied()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        string PathOf(TaxHolder holder) => $"/accounts/{holder.AccountId}/fund-tax-lines";
        (await FundChargeHttp.GetAsync(world.Fund.Customer, PathOf(world.A))).GetProperty("totalCount").GetInt32().ShouldBe(0);
        await world.RiseAsync();
        await world.RunAsync(Monday);

        foreach (var token in new[] { world.Fund.Customer, world.Fund.Adviser, world.Admin })
        {
            var page = await FundChargeHttp.GetAsync(token, PathOf(world.A));
            page.GetProperty("totalCount").GetInt32().ShouldBe(1);
            var line = Items(page).ShouldHaveSingleItem();
            (line.GetProperty("managedFundId").GetGuid(), FundHttp.Text(line, "managedFundName"), FundHttp.Text(line, "symbol") is { Length: > 0 },
                line.GetProperty("taxYear").GetInt32(), line.GetProperty("quarter").GetInt32(), FundHttp.Text(line, "from"), FundHttp.Text(line, "to"))
                .ShouldBe((world.FundId, world.Fund.Fund.Name, true, 2022, 3, "2021-12-29", "2021-12-31"));
            (line.GetProperty("accountId").GetGuid(), Number(line, "attributedAmount"), Number(line, "netTax"), FundHttp.Text(line, "outcome"),
                Number(line, "units"), Number(line, "price")).ShouldBe((world.A.AccountId, 1_830m, 172.40m, "UnitsCancelled", 165.4511m, 1.0420m));
            line.GetProperty("transactionId").ValueKind.ShouldBe(JsonValueKind.String);
        }

        (await SendAsync(null, PathOf(world.A))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var (token, holder) in new[] { (world.Fund.Customer, world.B), (world.Fund.Adviser, world.B), (south.Admin, world.A), (south.Customer, world.A) })
        {
            (await SendAsync(token, PathOf(holder))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await ShouldRefuseAsync(world.Admin, PathOf(world.A) + "?pageSize=101", "PageSize");
    }

    [Test]
    public async Task TheItemsThatExist_NameTheTax()
    {
        var world = await FundTaxWorld.LaunchAsync();
        async Task ShouldShowAsync(string? through, int open)
        {
            var listed = Items(await FundChargeHttp.GetAsync(world.Admin, FundHttp.Path)).ShouldHaveSingleItem();
            foreach (var item in new[] { await FundHttp.GetAsync(world.Admin, world.FundId), listed })
            {
                (FundHttp.Text(item, "attributedThrough"), item.GetProperty("openFundTaxQuarters").GetInt32()).ShouldBe((through, open));
            }
        }

        await ShouldShowAsync(null, 0);
        world = await FundTaxWorld.WorkedOutAsync("East Advisory", "east-advisory");
        await ShouldShowAsync("2022-01-02", 1);
        FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/tax-settings"), "attributedThrough").ShouldBe("2022-01-02");
        await world.RiseAsync();
        await world.RunAsync(Monday);
        await ShouldShowAsync("2022-01-03", 1);

        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();
        var tax = quarter.Lines.Single(line => line.AccountId == world.A.Account);
        var lines = Items(await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/unit-register/lines?accountId={world.A.AccountId}"));
        lines.Select(line => (FundHttp.Text(line, "reason"), Number(line, "units"), FundHttp.Text(line, "dealingInstructionId"), FundHttp.Text(line, "fundTaxLineId")))
            .First().ShouldBe(("Tax", 165.4511m, null, tax.PublicId.ToString()));
        FundHttp.Text(lines[^1], "fundTaxLineId").ShouldBeNull();

        var transactionId = (await FundTaxDb.TransactionAsync(tax.TransactionId!.Value)).PublicId;
        var transactions = Items(await FundChargeHttp.GetAsync(world.Fund.Customer, "/transactions?pageSize=100"));
        foreach (var row in new[]
                 {
                     await FundChargeHttp.GetAsync(world.Fund.Customer, $"/transactions/{transactionId}"),
                     transactions.Single(row => row.GetProperty("id").GetGuid() == transactionId)
                 })
        {
            var fundTax = row.GetProperty("fundTax");
            Fields(fundTax).ShouldBe(["managedFundId", "managedFundName", "fundTaxQuarterId", "fundTaxLineId", "taxYear", "from", "to", "outcome"]);
            (fundTax.GetProperty("managedFundId").GetGuid(), fundTax.GetProperty("fundTaxQuarterId").GetGuid(), fundTax.GetProperty("fundTaxLineId").GetGuid(),
                FundHttp.Text(fundTax, "to"), FundHttp.Text(fundTax, "outcome"))
                .ShouldBe((world.FundId, quarter.PublicId, tax.PublicId, "2021-12-31", "UnitsCancelled"));
            FundHttp.Text(row.GetProperty("unitDealing"), "dealingInstructionId").ShouldBeNull();
            row.GetProperty("fundTaxPayment").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        transactions.Where(row => row.GetProperty("id").GetGuid() != transactionId)
            .ShouldAllBe(row => row.GetProperty("fundTax").ValueKind == JsonValueKind.Null);
    }
}
