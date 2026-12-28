using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;
using MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;
using MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// Managed-funds R34 to R36: a fund account that holds cash and a holding is valued and is in the ledger, and is in no
/// figure about Customers. One test per row of R35: the figure is read in a Tenant whose fund has no account, then again
/// with a fund account of fifty times the size, after the same runs, and must be the same. The second run also stores the
/// fund valuations of the fund, which no figure about Customers reads (fund-valuation R31).
/// </summary>
[Parallelizable]
public partial class CountedOnceTests : TestBase
{
    /// <summary>The last final day, through which every run of a test goes.</summary>
    private static DateOnly Last => ValuationRunDb.LastFinalDay;

    /// <summary>The first day of the month before, so that a whole month is billed.</summary>
    private static DateOnly First => new DateOnly(Last.Year, Last.Month, 1).AddMonths(-1);

    private static string Period => $"?from={Day(First)}&to={Day(Last)}";

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Ned with a Custodial USD account opened on <see cref="First"/> with 100,000.00 and 100 units.</summary>
    private sealed record World(FundWorld Funds, Guid Ned, Guid Instrument, DateTimeOffset At)
    {
        public int TenantId => Funds.Tenant.Id;
        public Guid TenantPublicId => Funds.Tenant.PublicId;
        public Guid CustomerId => Funds.People.Customer.PublicId;
        public string TenantQuery => $"tenantId={TenantPublicId}";
    }

    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("USD");
        await CustomerPerformanceDb.SetReportingCurrencyAsync(funds.Tenant.Id, "USD");
        var instrument = await CustodialHttp.CreateInstrumentAsync(funds.Admin, "VTI", "USD", price: null);
        for (var day = First; day <= ValuationHttp.Today; day = day.AddDays(1))
        {
            await ValuationHttp.AddPriceAsync(instrument, "USD", day, 20m);
        }

        var ned = await InterestHttp.OpenCustodialAsync(funds.Tenant.Id, funds.Admin, funds.People.Customer.PublicId);
        await FillAsync(ned, instrument, 100_000m, 100m);
        return new World(funds, ned, instrument, DateTimeOffset.UtcNow);
    }

    private static async Task FillAsync(Guid accountId, Guid instrumentId, decimal cash, decimal quantity)
    {
        var at = new DateTimeOffset(First.ToDateTime(new TimeOnly(1, 0)), TimeSpan.Zero);
        await FundAccountHttp.AddCashAsync(accountId, cash, at);
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            accountId, "StockIn", instrumentId, quantity, at.AddHours(1).ToString("O"), cost: quantity * 18m);
        await ValuationRunDb.SetCreatedAsync(accountId, First);
    }

    /// <summary>The fund account: 5,000,000.00 and 5,000 units from <see cref="First"/>, the start day of the fund.</summary>
    private static async Task<Guid> AddFundAccountAsync(World world)
    {
        var id = await world.Funds.OpenAsync();
        await FillAsync(id, world.Instrument, 5_000_000m, 5_000m);
        await FundValuationDb.StartOnAsync(world.Funds.FundId, First);
        return id;
    }

    /// <summary>The valuation run and the advisory fee run, as their daily jobs do.</summary>
    private static async Task RunAsync(World world)
    {
        await ValuationRunDb.RunAsync(world.TenantId, Last);
        await AdvisoryFeeDb.RunAsync(world.TenantId, Last);
    }

    /// <summary>Reads the figure without and with the fund account; <paramref name="holds"/> is something of Ned's that
    /// proves the first read was not an empty one.</summary>
    private static async Task FigureIsTheSameAsync(World world, string holds, Func<Task<string>> read)
    {
        await AdvisoryFeeDb.InsertScheduleAsync(world.TenantId, "USD", First, new FeeBand(0m, 1m));
        await RunAsync(world);
        var without = await read();
        without.ShouldContain(holds);

        await AddFundAccountAsync(world);
        await RunAsync(world);
        (await FundValuationDb.StoredAsync(world.Funds.FundId)).ShouldAllBe(row => row.NetAssetValue == 5_100_000m && row.Complete);
        (await FundValuationDb.ValuedThroughAsync(world.Funds.FundId)).ShouldBe(Last);

        (await read()).ShouldBe(without);
    }

    [GeneratedRegex("\"asOf\":\"[^\"]*\"|As of: [0-9: -]+UTC")]
    private static partial Regex ReadAt();

    /// <summary>The answers of the calls, one per line, without the time of the read.</summary>
    private static async Task<string> AnswersAsync(params (string Token, string Path)[] calls)
    {
        var answers = new List<string>();
        foreach (var (token, path) in calls)
        {
            var response = await TenantHttp.Send(HttpMethod.Get, path, token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{path} {content}");
            answers.Add(ReadAt().Replace(content, string.Empty));
        }

        return string.Join('\n', answers);
    }

    /// <summary>The text of a report the TenantAdmin asks for, made at the time of <paramref name="world"/>.</summary>
    private static async Task<string> ReportAsync(World world, Guid reportId, object parameters)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/request", world.Funds.Admin, new { reportId, parameters });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, content);
        using var json = JsonDocument.Parse(content);
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await FixedClockReportJob.ExecuteAsync(executionId, world.At);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        return ReadAt().Replace(
            GenerateFundsUnderManagementReportTests.Text(
                await GenerateFundsUnderManagementReportTests.ReadFileAsync(world.TenantPublicId, executionId)),
            string.Empty);
    }

    private static object Dates => new { from = Day(First), to = Day(Last) };

    [Test]
    public async Task NetWorth_OfTheFirmAnAdviserAndACustomer_IsTheSame()
    {
        var world = await CreateAsync();

        await FigureIsTheSameAsync(world, "2000", () => AnswersAsync(
            (world.Funds.Admin, "/net-worth"),
            (world.Funds.Admin, $"/net-worth?customerId={world.CustomerId}"),
            (world.Funds.System, $"/net-worth?{world.TenantQuery}"),
            (world.Funds.Adviser, "/net-worth"),
            (world.Funds.Customer, "/net-worth")));
    }

    [Test]
    public async Task FundsUnderManagement_TheSeriesTheMovementAndTheReport_AreTheSame()
    {
        var world = await CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.TenantPublicId, FundsReportHttp.ReportId);
        const string series = "/net-worth/funds-under-management";

        await FigureIsTheSameAsync(world, "102000", async () =>
            await AnswersAsync(
                (world.Funds.Admin, series + Period),
                (world.Funds.System, $"{series}{Period}&{world.TenantQuery}"),
                (world.Funds.Adviser, series + Period),
                (world.Funds.Customer, series + Period),
                (world.Funds.Admin, $"{series}/movement{Period}"),
                (world.Funds.Adviser, $"{series}/movement{Period}"))
            + await ReportAsync(world, FundsReportHttp.ReportId, Dates));
    }

    [Test]
    public async Task TheAdvisoryFee_IsAccruedAndChargedOnNoFundAccount()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        await AdvisoryFeeDb.InsertScheduleAsync(world.TenantId, "USD", First, new FeeBand(0m, 1m));
        await ValuationRunDb.RunAsync(world.TenantId, Last);

        var run = await AdvisoryFeeDb.RunAsync(world.TenantId, Last);

        (run.AccountsProcessed, run.AccountsFailed, run.ChargesCreated, run.CollectionsPosted).ShouldBe((1, 0, 1, 1));
        run.DaysAccrued.ShouldBe(Last.DayNumber - First.DayNumber + 1);
        (await AdvisoryFeeDb.RowsAsync(world.Ned)).ShouldNotBeEmpty();
        (await AdvisoryFeeDb.RowsAsync(fund)).ShouldBeEmpty();
        (await AdvisoryFeeDb.AccruedThroughAsync(fund)).ShouldBeNull();
        (await AnswersAsync((world.Funds.Admin, $"/accounts/{fund}/cash-balance"))).ShouldContain("5000000");

        // Whoever asks for the one account.
        (await AdvisoryFeeDb.AccrueAsync(fund, Last)).Accrued.ShouldBe(0);
        (await AdvisoryFeeDb.RowsAsync(fund)).ShouldBeEmpty();
    }

    /// <summary>Fund-charges R34, R42: a Customer who holds units pays the advisory fee on their value at the price of the day, which is
    /// after the charges of the fund. The charges themselves are on no Account of a Customer.</summary>
    [Test]
    public async Task TheChargesOfAFund_AreInItsPrice_AndTheAdvisoryFeeCountsTheUnitsAtIt()
    {
        var day = FundChargeWorld.March(5);
        var (world, _) = await FundChargeWorld.WithChargesAsync();
        await AdvisoryFeeDb.InsertScheduleAsync(world.Fund.Tenant.Id, "NZD", FundChargeWorld.March(1), new FeeBand(0m, 1m));
        await world.RunAsync(day);

        await AdvisoryFeeDb.RunAsync(world.Fund.Tenant.Id, day);

        var price = (await FundUnitDb.PricesAsync(world.FundId)).Single(row => row.Date == day);
        price.NetAssetValue.ShouldBeLessThan(1_095_000m);
        (await AdvisoryFeeDb.RowsAsync(world.HolderId!.Value)).Single(row => row.Date == day).Value
            .ShouldBe(decimal.Round(FundChargeWorld.Units * price.Price!.Value, 2, MidpointRounding.AwayFromZero));
        (await AnswersAsync((world.Admin, $"/transactions?accountId={world.HolderId}&pageSize=100"))).ShouldNotContain("\"type\":\"Fee\"");
    }

    /// <summary>Fund-tax R45: the tax of a fund reaches who holds its units and nobody else, and moves no unit price.</summary>
    [Test]
    public async Task TheTaxOfAFund_IsOnNoAccountWithoutUnits_AndMovesNoPrice()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var other = await CustodialHttp.OpenCustodialAsync(world.Admin, world.A.Customer.PublicId, "A cash NZD", "NZD");
        await FundAccountHttp.AddCashAsync(other, 100m, FundValuationDb.At(FundTaxWorld.Monday));
        await world.RiseAsync();
        var path = $"/transactions?accountId={other}&pageSize=100";
        var before = await AnswersAsync((world.Admin, path));

        await world.RunAsync(FundTaxWorld.Monday.AddDays(2));

        (await world.QuartersAsync()).ShouldHaveSingleItem().TaxPayable.ShouldBe(120.53m);
        (await AnswersAsync((world.Admin, path))).ShouldBe(before);
        (await AnswersAsync((world.Admin, $"/accounts/{other}/fund-tax-lines"))).ShouldContain("\"totalCount\":0");
        (await FundUnitDb.PricesAsync(world.FundId)).Where(row => row.Date >= FundTaxWorld.Monday).Select(row => row.Price)
            .ShouldBe([1.0420m, 1.0420m, 1.0420m]);
    }

    [Test]
    public async Task TheInterestRun_AccruesAndPostsOnNoFundAccount()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        await InterestDb.InsertScheduleAsync(world.TenantId, "USD", First);

        await InterestDb.RunAsync(world.TenantId, Last);

        var run = (await InterestDb.RunsAsync(world.TenantId)).Single();
        (run.AccountsProcessed, run.AccountsFailed, run.PostingCount).ShouldBe((1, 0, 1));
        (await InterestDb.RowsAsync(world.Ned)).ShouldNotBeEmpty();
        (await InterestDb.RowsAsync(fund)).ShouldBeEmpty();
        (await InterestDb.PostingsAsync(fund)).ShouldBeEmpty();
        (await InterestDb.AccruedThroughAsync(fund)).ShouldBeNull();

        // Whoever asks for the one account.
        (await InterestDb.AccrueAndPostAsync(fund, Last, Last)).ShouldBe((0, null));
        (await InterestDb.RowsAsync(fund)).ShouldBeEmpty();
        (await InterestDb.PostingsAsync(fund)).ShouldBeEmpty();
    }

    /// <summary>Interest-run R12: the cut-off date of a currency is the latest day an account is accrued through. The day of
    /// a fund account, which no run sets, would move it.</summary>
    [Test]
    public async Task TheCutOffDateOfARateSchedule_ReadsNoFundAccount()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        await InterestHttp.SetAccruedThroughAsync(fund, InterestHttp.Today.AddDays(10));

        var response = await InterestHttp.Send(
            HttpMethod.Post, InterestHttp.Schedules, world.Funds.Admin,
            InterestHttp.ScheduleBody("USD", InterestHttp.Today.AddDays(1), InterestHttp.Band(0m, 3m)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task FeeIncome_AndItsReport_AreTheSame()
    {
        var world = await CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.TenantPublicId, FeeReportHttp.ReportId);

        await FigureIsTheSameAsync(world, "Ned", async () =>
            await AnswersAsync(
                (world.Funds.Admin, $"/fees/income{Period}"),
                (world.Funds.System, $"/fees/income{Period}&{world.TenantQuery}"),
                (world.Funds.Adviser, $"/fees/income{Period}"))
            + await ReportAsync(world, FeeReportHttp.ReportId, Dates));
    }

    [Test]
    public async Task AccountMonitoring_ReadsNoFactOfAFundAccount()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        await MonitoringDb.SetMonitoringAsync(world.TenantId, [MonitoringRule.PayerName, MonitoringRule.ExpectedDeposits]);
        await AddDepositAsync(fund, 900_000m, "SOMEBODY ELSE");
        await AddDepositAsync(world.Ned, 10m, "SOMEBODY ELSE");

        MonitoringCheckOutcome? outcome = null;
        await Should.NotThrowAsync(async () => outcome = await MonitoringDb.CheckAsync(world.TenantId));

        (outcome!.Customers, outcome.Failed).ShouldBe((1, 0));
        (await MonitoringDb.AlertsAsync(world.CustomerId)).Select(alert => alert.Rule).ShouldBe([MonitoringRule.PayerName]);
        (await MonitoringHttp.AlertCountAsync()).ShouldBe(1);
    }

    /// <summary>A deposit with its bank receipt, written straight to the database.</summary>
    private static async Task AddDepositAsync(Guid accountId, decimal amount, string payerName)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var deposit = Transaction.PostBankDeposit(
            account.TenantId, account.Id, account.Currency, amount, DateTimeOffset.UtcNow, TransactionSource.BankFeed(Guid.NewGuid()),
            new BankReceipt(ValuationHttp.Today, account.DepositReference!.Value, payerName, "12-3456-7890042-00"));
        deposit.CreatedBy = "test";
        deposit.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(deposit);
        await db.SaveChangesAsync();
    }

    [Test]
    public async Task TheReportsAboutCustomers_AreTheSame()
    {
        var world = await CreateAsync();
        Guid[] reports =
        [
            BatchHttp.AdviserBalancesId, BatchHttp.StatementId, BatchHttp.PerformanceId, BatchHttp.TransactionsId, RegisterReportHttp.ReportId
        ];
        foreach (var report in reports)
        {
            await PerformanceReportHttp.GrantAsync(world.TenantPublicId, report);
        }

        var adviserId = world.Funds.People.Adviser.PublicId;
        var ofNed = new { customerId = world.CustomerId, from = Day(First), to = Day(Last) };
        await FigureIsTheSameAsync(world, "Ned", async () => string.Join('\n',
            await ReportAsync(world, BatchHttp.AdviserBalancesId, new { adviserId }),
            await ReportAsync(world, BatchHttp.AdviserBalancesId, new { adviserId, date = Day(Last) }),
            await ReportAsync(world, BatchHttp.StatementId, ofNed),
            await ReportAsync(world, BatchHttp.PerformanceId, ofNed),
            await ReportAsync(world, BatchHttp.TransactionsId, ofNed),
            await ReportAsync(world, RegisterReportHttp.ReportId, new { })));
    }

    [Test]
    public async Task TheCustomersOfAReportBatch_AreTheSame()
    {
        var world = await CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.TenantPublicId, BatchHttp.StatementId);
        foreach (var customer in new[] { world.CustomerId, world.Funds.People.OtherCustomer.PublicId })
        {
            await BatchHttp.TurnAsync(world.Funds.Admin, customer, BatchHttp.StatementId, enabled: true);
        }

        await FigureIsTheSameAsync(world, world.CustomerId.ToString(), async () =>
        {
            using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var report = await db.Reports.AsNoTracking().SingleAsync(row => row.PublicId == BatchHttp.StatementId);
            var customers = await scope.ServiceProvider.GetRequiredService<BatchCustomers>()
                .ForAsync(world.TenantId, report.Id, First, Last, CancellationToken.None);
            return string.Join(' ', customers.Select(customer => customer.PublicId));
        });
    }

    /// <summary>A fund account follows no portfolio (R31). An assignment that no route can make is not rebalanced.</summary>
    [Test]
    public async Task TheRebalanceOfAPortfolio_ReachesNoFundAccount()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        var portfolio = await RebalanceHttp.CreatePortfolioAsync(world.Funds.Admin, "USD", (world.Instrument, 100m));
        await RebalanceHttp.InsertAssignmentAsync(world.Ned, portfolio);
        await RebalanceHttp.InsertAssignmentAsync(fund, portfolio);

        foreach (var token in new[] { world.Funds.Admin, world.Funds.System, world.Funds.Adviser })
        {
            var response = await TenantHttp.Send(HttpMethod.Post, $"/portfolios/{portfolio}/rebalance", token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted, content);
            content.ShouldContain(world.Ned.ToString());
            content.ShouldNotContain(fund.ToString());
        }
    }

    [Test]
    public async Task TheValuationRun_StoresEveryDayOfAFundAccount_FromItsFirst()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);

        var run = await ValuationRunDb.RunAsync(world.TenantId, Last);

        (run.AccountsProcessed, run.AccountsFailed).ShouldBe((2, 0));
        var stored = await ValuationRunDb.StoredAsync(fund);
        stored.Select(row => row.Date).ShouldBe(ValuationRunDb.Days(First, Last));
        stored.ShouldAllBe(row => row.Total == 5_100_000m);
        (await ValuationRunDb.ValuedThroughAsync(fund)).ShouldBe(Last);
        (await FundAccountHttp.ItemAsync(world.Funds.Admin, fund)).GetProperty("valuedThrough").GetString().ShouldBe(Day(Last));
        (await AnswersAsync((world.Funds.Admin, $"/accounts/{fund}/valuations{Period}"))).ShouldContain("5100000");
        (await AnswersAsync((world.Funds.Admin, $"/accounts/{fund}/valuation?date={Day(Last)}"))).ShouldContain("5100000");
    }

    [Test]
    public async Task TheLedgerCheckTheRepairAndTheReplay_CoverAFundAccount_AndNameTheFund()
    {
        var world = await CreateAsync();
        var fund = await AddFundAccountAsync(world);
        // A StockOut of 10 units releases 180.00; one stored with another cost differs from the walk.
        foreach (var account in new[] { fund, world.Ned })
        {
            var stockOut = await PostedBeforeTheEntryCheck.InsertSecurityAsync(
                account, "StockOut", world.Instrument, 10m, DateTimeOffset.UtcNow.AddHours(-1).ToString("O"));
            await LedgerReplayHttp.SetLegCostAsync(stockOut, -100m);
        }

        foreach (var (token, accountId, rows) in new[]
                 {
                     (world.Funds.System, null, 2), (world.Funds.System, fund.ToString(), 1), (world.Funds.Admin, (string?)null, 2)
                 })
        {
            var check = await LedgerReplayHttp.ReadOkAsync(await LedgerCheckHttp.GetAsync(token, world.TenantPublicId, accountId));
            Owners(check.GetProperty("holdings"), world, fund).ShouldBe(rows);
        }

        var repair = await LedgerReplayHttp.ReadOkAsync(
            await LedgerReplayHttp.SendRepairAsync(world.Funds.System, LedgerReplayHttp.Body(world.TenantPublicId)));
        Owners(repair.GetProperty("rebuilt"), world, fund).ShouldBe(2);

        foreach (var (token, tenant) in new[] { (world.Funds.System, world.TenantPublicId.ToString()), (world.Funds.Admin, null) })
        {
            var list = await LedgerReplayHttp.ReadOkAsync(await LedgerReplayHttp.GetListAsync(token, tenant));
            Owners(list.GetProperty("items"), world, fund).ShouldBe(2);
            var replay = LedgerReplayHttp.Items(list).Single(item => LedgerReplayHttp.AccountOf(item) == fund);
            var item = await LedgerReplayHttp.ReadOkAsync(await LedgerReplayHttp.GetItemAsync(token, replay.GetProperty("id").GetGuid()));
            item.GetProperty("account").GetRawText().ShouldBe(replay.GetProperty("account").GetRawText());
        }
    }

    /// <summary>Fund-income R33: two Tenants have the same fund, the same week and the same holder of units, and the fund of one has
    /// tax settings. Its income is in no fund valuation, no unit price, no charge, no entry and no Account of a Customer.</summary>
    [Test]
    public async Task TheIncomeOfAFund_ChangesNoPriceNoChargeAndNoEntry()
    {
        var with = await WeekOfAFundAsync(stated: true, "North Advisory", "north-advisory");
        var without = await WeekOfAFundAsync(stated: false, "South Advisory", "south-advisory");

        (with.Incomes, without.Incomes).ShouldBe((6, 0));
        with.Everything.ShouldBe(without.Everything);
    }

    private static async Task<(int Incomes, string Everything)> WeekOfAFundAsync(bool stated, string name, string code)
    {
        var world = await FundIncomeWorld.CreateAsync(stated, unit: true, name, code);
        await world.RunAsync(FundIncomeWorld.Thursday);
        var ned = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.Customer.PublicId, "Units", "NZD");
        await ValuationRunDb.SetCreatedAsync(ned, FundIncomeWorld.Friday);
        await FundUnitDb.IssueAsync(world.FundId, ned, FundIncomeWorld.Thursday, 1_000_000m);
        await world.AddTheWeekAsync();
        await world.RunAsync(FundIncomeWorld.Wednesday);

        var prices = await FundUnitDb.PricesAsync(world.FundId);
        prices.Select(row => row.Price).Distinct().Count().ShouldBeGreaterThan(3);
        var entries = await FundIncomeDb.InDbAsync(db => db.TransactionCashLegs.IgnoreQueryFilters()
            .Join(db.Transactions.IgnoreQueryFilters(), leg => leg.TransactionId, row => row.Id, (leg, row) => new { row.TenantId, row.Type, leg.Amount })
            .Where(row => row.TenantId == world.Fund.Tenant.Id).OrderBy(row => row.Type).ThenBy(row => row.Amount).ToListAsync());
        string[] everything =
        [
            .. (await FundValuationDb.StoredAsync(world.FundId)).Select(row => $"value {row.Date:O} {row.Assets} {row.Liabilities} {row.Lines.Count}"),
            .. prices.Select(row => $"price {row.Date:O} {row.Price} {row.Status}"),
            .. (await FundChargeDb.AccrualsAsync(world.FundId)).Select(row => $"charge {row.Date:O} {row.Kind} {row.Amount}"),
            .. (await ValuationRunDb.StoredAsync(ned)).Select(row => $"account {row.Date:O} {row.Total}"),
            .. entries.Select(row => $"entry {row.Type} {row.Amount}")
        ];
        return ((await world.StoredAsync()).Count, string.Join('\n', everything));
    }

    /// <summary>Asserts the owner that each row names, and counts the rows (R15).</summary>
    private static int Owners(JsonElement rows, World world, Guid fund)
    {
        foreach (var account in rows.EnumerateArray().Select(row => row.GetProperty("account")))
        {
            var ofTheFund = account.GetProperty("id").GetGuid() == fund;
            FundHttp.Text(account, "customerId").ShouldBe(ofTheFund ? null : world.CustomerId.ToString());
            FundHttp.Text(account, "managedFundId").ShouldBe(ofTheFund ? world.Funds.FundId.ToString() : null);
            FundHttp.Text(account, "managedFundName").ShouldBe(ofTheFund ? world.Funds.Fund.Name : null);
        }

        return rows.GetArrayLength();
    }
}
