using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// Managed-funds R16, R32, R33: each reconciliation compares an account at the bank or at the custodian with the Custodial
/// accounts of its pool only, and the routes and the two reports name a fund's record apart.
/// </summary>
[Parallelizable]
public class FundReconciliationTests : TestBase
{
    private const string BankPath = "/bank-reconciliations";
    private const string CustodianPath = "/custodian-reconciliations";
    private static readonly Guid BankReportId = Guid.Parse("3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33");
    private static readonly Guid CustodianReportId = Guid.Parse("8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb");

    /// <summary>Ned with 1,000.00 USD and 10 units, and the fund with 5,000.00 USD and 40 units of the same Instrument, each
    /// with its own account at the bank and at the custodian.</summary>
    private sealed record World(
        FundWorld Funds, Guid Ned, Guid FundAccount, Guid Instrument,
        ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank, SafekeepingAccount Safekeeping, SafekeepingAccount FundSafekeeping)
    {
        public string Admin => Funds.Admin;

        /// <summary>The two routes: the path, the field and the id of the Customers' pool, then those of the fund, and the
        /// two objects that name the account on an item.</summary>
        public IEnumerable<Route> Routes =>
        [
            new(BankPath, "clientMoneyAccountId", ClientMoney.PublicId, "fundBankAccountId", FundBank.PublicId,
                "clientMoneyAccount", "fundBankAccount", "FundBankAccountId", "ClientMoneyAccountId"),
            new(CustodianPath, "safekeepingAccountId", Safekeeping.PublicId, "fundSafekeepingAccountId", FundSafekeeping.PublicId,
                "safekeepingAccount", "fundSafekeepingAccount", "FundSafekeepingAccountId", "SafekeepingAccountId")
        ];
    }

    private sealed record Route(
        string Path, string CustomersField, Guid CustomersId, string FundField, Guid FundId,
        string CustomersObject, string FundObject, string FundKey, string CustomersKey);

    private static async Task<World> CreateAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var funds = await FundWorld.ForAsync(name, code, "USD");
        var ned = await CustodialHttp.OpenCustodialAsync(funds.Admin, funds.People.Customer.PublicId);
        var clientMoney = await BankFeedHttp.ClientMoneyAccountAsync(funds.Tenant.Id);
        var safekeeping = await SafekeepingHttp.EnsureActiveAsync(funds.Tenant.Id, "USD");
        var fundAccount = await funds.OpenAsync();
        var instrument = await CustodialHttp.CreateInstrumentAsync(funds.Admin, "VTI", "USD", price: null);
        foreach (var (account, cash, quantity) in new[] { (ned, 1_000m, 10m), (fundAccount, 5_000m, 40m) })
        {
            await FundAccountHttp.AddCashAsync(account, cash);
            await PostedBeforeTheEntryCheck.InsertSecurityAsync(
                account, "StockIn", instrument, quantity, DateTimeOffset.UtcNow.AddMinutes(-5).ToString("O"), cost: quantity * 18m);
        }

        return new World(funds, ned, fundAccount, instrument, clientMoney,
            await FundOutsideHttp.BankAccountAsync(funds.Fund), safekeeping, await FundOutsideHttp.SafekeepingAccountAsync(funds.Fund));
    }

    private static Task<HttpResponseMessage> RunNowAsync(string token, string path, params (string Field, Guid Id)[] fields) =>
        TenantHttp.Send(HttpMethod.Post, path, token, fields.ToDictionary(field => field.Field, field => field.Id));

    private static async Task<JsonElement> RunAsync(string token, string path, string field, Guid id)
    {
        var created = await FundHttp.JsonAsync(await RunNowAsync(token, path, (field, id)), HttpStatusCode.Created);
        return await GetAsync(token, $"{path}/{created.GetProperty("id").GetGuid()}");
    }

    private static async Task<JsonElement> GetAsync(string token, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, token), HttpStatusCode.OK);

    private static List<string> Kinds(JsonElement run) =>
        run.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("kind").GetString()!).ToList();

    /// <summary>R33: the item names its account in the object of its kind, with the other one null, and its fund.</summary>
    private static void ShouldName(JsonElement item, World world, Route route, bool ofTheFund)
    {
        var (named, other) = ofTheFund ? (route.FundObject, route.CustomersObject) : (route.CustomersObject, route.FundObject);
        item.TryGetProperty(named, out var account).ShouldBeTrue(item.ToString());
        account.ValueKind.ShouldBe(JsonValueKind.Object, item.ToString());
        account.GetProperty("id").GetGuid().ShouldBe(ofTheFund ? route.FundId : route.CustomersId);
        item.TryGetProperty(other, out var absent).ShouldBeTrue(item.ToString());
        absent.ValueKind.ShouldBe(JsonValueKind.Null);
        FundHttp.Text(item, "managedFundId").ShouldBe(ofTheFund ? world.Funds.FundId.ToString() : null);
        FundHttp.Text(item, "managedFundName").ShouldBe(ofTheFund ? world.Funds.Fund.Name : null);
    }

    [Test]
    public async Task ABankReconciliation_ReadsTheCashOfItsPoolOnly()
    {
        var world = await CreateAsync();
        var payee = await NominatedBankAccountHttp.AddAsync(world.Funds.Adviser, world.Funds.People.Customer.PublicId);
        await NominatedBankAccountHttp.VerifyAsync(world.Admin, payee);
        await WithdrawalHttp.RequestAsync(world.Funds.Adviser, world.Ned, payee, 250m);
        await BankFeedHttp.PullAsync();

        var ofTheCustomers = await RunAsync(world.Admin, BankPath, "clientMoneyAccountId", world.ClientMoney.PublicId);
        var ofTheFund = await RunAsync(world.Admin, BankPath, "fundBankAccountId", world.FundBank.PublicId);

        ofTheCustomers.GetProperty("custodialCash").GetDecimal().ShouldBe(1_000m);
        ofTheCustomers.GetProperty("reservedCash").GetDecimal().ShouldBe(250m);
        ofTheFund.GetProperty("custodialCash").GetDecimal().ShouldBe(5_000m);
        ofTheFund.GetProperty("reservedCash").GetDecimal().ShouldBe(0m);
        Kinds(ofTheCustomers).ShouldBe(["OtherLedgerCash"]);
        Kinds(ofTheFund).ShouldBe(["OtherLedgerCash"]);
        ofTheFund.GetProperty("items")[0].GetProperty("amount").GetDecimal()
            .ShouldBe(ofTheCustomers.GetProperty("items")[0].GetProperty("amount").GetDecimal() * 5m);
    }

    [Test]
    public async Task ACustodianReconciliation_ReadsTheHoldingsOfItsPoolOnly()
    {
        var world = await CreateAsync();
        TransferHttp.Feed.SetPositions(world.Safekeeping.AccountNumber, [new("VTI", "USD", 10m)]);
        TransferHttp.Feed.SetPositions(world.FundSafekeeping.AccountNumber, [new("VTI", "USD", 40m)]);
        await TransferHttp.PullAsync();

        foreach (var (field, id, quantity) in new[]
                 {
                     ("safekeepingAccountId", world.Safekeeping.PublicId, 10m), ("fundSafekeepingAccountId", world.FundSafekeeping.PublicId, 40m)
                 })
        {
            var run = await RunAsync(world.Admin, CustodianPath, field, id);

            run.GetProperty("status").GetString().ShouldBe("Agreed", run.ToString());
            var line = run.GetProperty("lines").EnumerateArray().Single();
            line.GetProperty("platformQuantity").GetDecimal().ShouldBe(quantity);
            line.GetProperty("custodianQuantity").GetDecimal().ShouldBe(quantity);
        }
    }

    [Test]
    public async Task ARun_TheListAndTheOverview_NameTheRecordOfTheFundApart()
    {
        var world = await CreateAsync();
        foreach (var route in world.Routes)
        {
            var overview = (await GetAsync(world.Admin, $"{route.Path}/overview")).GetProperty("items").EnumerateArray().ToList();
            overview.Count.ShouldBe(2, "an active account has an entry before its first run");
            overview.ShouldAllBe(entry => entry.GetProperty("latest").ValueKind == JsonValueKind.Null);

            var ofTheCustomers = await RunAsync(world.Admin, route.Path, route.CustomersField, route.CustomersId);
            var ofTheFund = await RunAsync(world.Admin, route.Path, route.FundField, route.FundId);

            ShouldName(ofTheCustomers, world, route, ofTheFund: false);
            ShouldName(ofTheFund, world, route, ofTheFund: true);
            Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();
            var all = (await GetAsync(world.Admin, route.Path)).GetProperty("items").EnumerateArray().ToList();
            all.Select(Id).ShouldBe([Id(ofTheFund), Id(ofTheCustomers)]);
            ShouldName(all[0], world, route, ofTheFund: true);
            ShouldName(all[1], world, route, ofTheFund: false);
            foreach (var (query, expected) in new[]
                     {
                         ($"{route.FundField}={route.FundId}", (Guid?)Id(ofTheFund)),
                         ($"{route.CustomersField}={route.CustomersId}", Id(ofTheCustomers)),
                         // An id of the other kind names nothing.
                         ($"{route.FundField}={route.CustomersId}", null),
                         ($"{route.CustomersField}={route.FundId}", null)
                     })
            {
                (await GetAsync(world.Admin, $"{route.Path}?{query}")).GetProperty("items").EnumerateArray().Select(run => (Guid?)Id(run))
                    .ShouldBe(expected is null ? [] : [expected], query);
            }

            overview = (await GetAsync(world.Admin, $"{route.Path}/overview")).GetProperty("items").EnumerateArray().ToList();
            overview.Count.ShouldBe(2);
            foreach (var ofFund in new[] { true, false })
            {
                var entry = overview.Single(row => FundHttp.Text(row, "managedFundId") is null != ofFund);
                ShouldName(entry, world, route, ofFund);
                ShouldName(entry.GetProperty("latest"), world, route, ofFund);
                Id(entry.GetProperty("latest")).ShouldBe(Id(ofFund ? ofTheFund : ofTheCustomers));
            }
        }
    }

    [Test]
    public async Task ARoute_TakesExactlyOneOfTheTwoIds_OfItsKind_AndOfThisTenant()
    {
        var world = await CreateAsync();
        var south = await CreateAsync("South Advisory", "south-advisory");
        foreach (var (route, other) in world.Routes.Zip(south.Routes))
        {
            var both = $"Send {route.CustomersField} or {route.FundField}, not both.";
            await FundHttp.ShouldRefuseAsync(
                await RunNowAsync(world.Admin, route.Path, (route.CustomersField, route.CustomersId), (route.FundField, route.FundId)),
                route.FundKey, both);
            await FundHttp.ShouldRefuseAsync(
                await TenantHttp.Send(
                    HttpMethod.Get, $"{route.Path}?{route.CustomersField}={route.CustomersId}&{route.FundField}={route.FundId}", world.Admin),
                route.FundKey, both);
            var neither = await FundHttp.JsonAsync(await RunNowAsync(world.Admin, route.Path), HttpStatusCode.BadRequest);
            neither.GetProperty("errors").TryGetProperty(route.CustomersKey, out _).ShouldBeTrue(neither.ToString());

            foreach (var (field, id) in new[]
                     {
                         (route.FundField, route.CustomersId), (route.CustomersField, route.FundId), (route.FundField, other.FundId),
                         (route.FundField, Guid.NewGuid())
                     })
            {
                (await RunNowAsync(world.Admin, route.Path, (field, id))).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{route.Path} {field}");
            }

            // The records of another Tenant are in none of its reads.
            var theirs = await RunAsync(south.Admin, other.Path, other.FundField, other.FundId);
            (await TenantHttp.Send(HttpMethod.Get, $"{route.Path}/{theirs.GetProperty("id").GetGuid()}", world.Admin))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await GetAsync(world.Admin, $"{route.Path}?{route.FundField}={other.FundId}")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Test]
    public async Task TheTwoReports_TakeTheFundsAccount_AndPrintTheNameOfTheFund()
    {
        var world = await CreateAsync();
        var south = await CreateAsync("South Advisory", "south-advisory");
        const string named = "Managed fund: North Balanced Fund";
        foreach (var (reportId, route, other) in new[] { BankReportId, CustodianReportId }.Zip(world.Routes, south.Routes))
        {
            await PerformanceReportHttp.GrantAsync(world.Funds.Tenant.PublicId, reportId);
            await RunAsync(world.Admin, route.Path, route.CustomersField, route.CustomersId);
            var run = await RunAsync(world.Admin, route.Path, route.FundField, route.FundId);

            var ofTheFund = await ReportAsync(world, reportId, new() { [route.FundField] = route.FundId });
            ofTheFund.ShouldContain(named);
            ofTheFund.IndexOf(named, StringComparison.Ordinal)
                .ShouldBeGreaterThan(ofTheFund.IndexOf("Tenant: North Advisory", StringComparison.Ordinal));
            var number = run.GetProperty(route.FundObject).GetProperty("accountNumber").GetString()!;
            ofTheFund.ShouldContain(number);
            (await ReportAsync(world, reportId, new() { [route.FundField] = route.FundId, ["reconciliationId"] = run.GetProperty("id").GetGuid() }))
                .ShouldContain(named);
            var ofTheCustomers = await ReportAsync(world, reportId, new() { [route.CustomersField] = route.CustomersId });
            ofTheCustomers.ShouldNotContain("Managed fund");
            if (reportId == CustodianReportId)
            {
                ofTheFund.ReplaceLineEndings(" ").ShouldContain("on the account of the managed fund North Balanced Fund");
                ofTheCustomers.ReplaceLineEndings(" ").ShouldContain("on every account held on the platform");
            }

            ofTheCustomers.ShouldNotContain(number);

            await FundHttp.ShouldRefuseAsync(
                await RequestAsync(world, reportId, new() { [route.CustomersField] = route.CustomersId, [route.FundField] = route.FundId }),
                route.FundField, $"Send {route.CustomersField} or {route.FundField}, not both.");
            await FundHttp.ShouldRefuseAsync(
                await RequestAsync(world, reportId, []), route.CustomersField, $"{route.CustomersField} is required.");
            foreach (var (field, id) in new[]
                     {
                         (route.FundField, route.CustomersId), (route.CustomersField, route.FundId), (route.FundField, other.FundId)
                     })
            {
                (await RequestAsync(world, reportId, new() { [field] = id })).StatusCode.ShouldBe(HttpStatusCode.NotFound, field);
            }

            var schedule = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Admin, new
            {
                reportId, parameters = new Dictionary<string, object> { [route.FundField] = route.FundId }, cron = "30 17 * * *", isActive = true
            });
            schedule.StatusCode.ShouldBe(HttpStatusCode.Created, await schedule.Content.ReadAsStringAsync());
        }
    }

    private static Task<HttpResponseMessage> RequestAsync(World world, Guid reportId, Dictionary<string, object> parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", world.Admin, new { reportId, parameters });

    private static async Task<string> ReportAsync(World world, Guid reportId, Dictionary<string, object> parameters)
    {
        var queued = await FundHttp.JsonAsync(await RequestAsync(world, reportId, parameters), HttpStatusCode.Accepted);
        var executionId = queued.GetProperty("id").GetGuid();
        await FixedClockReportJob.ExecuteAsync(executionId, DateTimeOffset.UtcNow);
        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        return GenerateFundsUnderManagementReportTests.Text(
            await GenerateFundsUnderManagementReportTests.ReadFileAsync(world.Funds.Tenant.PublicId, executionId));
    }
}
