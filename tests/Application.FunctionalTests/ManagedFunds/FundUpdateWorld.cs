using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The fund of docs/features/fund-update.md §1.1, 28 years early: the days have the same weekdays and the same 29 February. No route
/// writes a price, a fund valuation, an attribution or an applied quarter for a past day, so they are stored as they are given. The unit
/// has a price on each Friday and on the three days of the example that are no Friday, a pricing day in between has none, and the 60
/// weekly returns have the standard deviation of the example, 6.84% a year.
/// </summary>
internal sealed record FundUpdateWorld(FundWorld Fund)
{
    public static readonly DateOnly Launch = new(1999, 2, 1);
    public static readonly DateOnly FirstFriday = new(1999, 2, 5);
    public static readonly DateOnly OpeningDay = new(1999, 3, 31);
    public static readonly DateOnly PieDay = new(1999, 12, 29);
    public static readonly DateOnly AppliedDay = new(2000, 1, 3);
    public static readonly DateOnly QuarterEnd = new(2000, 3, 31);

    /// <summary>The Monday on which quarter 4 is applied.</summary>
    public static readonly DateOnly MondayOfApril = new(2000, 4, 3);

    private const int Weeks = 60;

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public static async Task<FundUpdateWorld> CreateAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD", "USD");
        await FundValuationDb.StartOnAsync(fund.FundId, Launch);
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId);
        var world = new FundUpdateWorld(fund);
        await world.AddDaysAsync(Launch, QuarterEnd);
        await world.AddPricesAsync();
        await FundIncomeDb.StateAsync(fund.FundId, PieDay);
        await world.AddAttributionsAsync();
        await world.AddAppliedQuarterAsync(3, new DateOnly(1999, 10, 1), new DateOnly(1999, 12, 31), AppliedDay, 1.0420m);
        await world.SetThroughAsync(QuarterEnd);
        return world;
    }

    /// <summary>A fund valuation of each day. Those of the past year add up to 358,680,000.00, 980,000.00 a day.</summary>
    public Task AddDaysAsync(DateOnly from, DateOnly to) =>
        InFundAsync($"""
            INSERT INTO [ValuationRuns] ([PublicId], [TenantId], [ThroughDate], [Trigger], [StartedAt], [CompletedAt], [AccountsProcessed], [AccountsFailed],
                [DaysValued], [DaysIncomplete], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @tenant, '{Text(to)}', 0, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
            DECLARE @run int = SCOPE_IDENTITY();
            WITH [Days] AS (
                SELECT CAST('{Text(from)}' AS date) AS [Day] UNION ALL SELECT DATEADD(day, 1, [Day]) FROM [Days] WHERE [Day] < '{Text(to)}')
            INSERT INTO [FundValuations] ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue],
                [Complete], [IncompleteLines], [ValuationRunId], [ValuedAt])
            SELECT @tenant, @fund, [Day], 'NZD', [Value] + [Owed], [Owed], [Value], 1, 0, @run, DATEADD(hour, 37, CAST([Day] AS datetime2))
            FROM [Days]
            CROSS APPLY (SELECT CASE [Day] WHEN '2000-03-31' THEN 838687.04 WHEN '1999-04-01' THEN 1121312.96 ELSE 980000.00 END AS [Value],
                CASE [Day] WHEN '2000-03-31' THEN 1415.32 ELSE 0 END AS [Owed]) [Figures]
            OPTION (MAXRECURSION 0);
            """);

    private Task AddPricesAsync()
    {
        var weekly = Enumerable.Range(0, Weeks + 1).Select(week => (FirstFriday.AddDays(7 * week), PriceOfWeek(week)));
        return AddPricesAsync([(Launch, 1.0000m), .. weekly, (OpeningDay, 1.0150m), (AppliedDay, 1.0420m)]);
    }

    /// <summary>A line from 1.0000 to the 1.0485 of the example with every second Friday about 0.0097 above it.</summary>
    private static decimal PriceOfWeek(int week) =>
        decimal.Round(1m + (0.0485m * week / Weeks) + (week % 2 == 0 ? 0m : week < 12 ? 0.0096m : 0.0097m), 4, MidpointRounding.AwayFromZero);

    public Task AddPricesAsync(params (DateOnly Day, decimal Price)[] prices) =>
        InFundAsync($"""
            INSERT INTO [UnitPrices] ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [Status], [Basis], [FundValuationId], [UnitPricingSettingsId],
                [PriceDecimals], [UnitsOnIssue], [NetAssetValue], [WorkedOutPrice], [HoldReasons], [Price], [PublishedAt], [ValuationRunId], [WorkedOutAt],
                [Created], [CreatedBy], [LastModified])
            SELECT NEWID(), @tenant, @fund, valuation.[ValuationDate], 1, 1, valuation.[Id], settings.[Id], 4, 800000, valuation.[NetAssetValue], price.[Price], 0,
                price.[Price], valuation.[ValuedAt], valuation.[ValuationRunId], valuation.[ValuedAt], valuation.[ValuedAt], N'test', valuation.[ValuedAt]
            FROM (VALUES {string.Join(", ", prices.Select(price => $"('{Text(price.Day)}', {Number(price.Price)})"))}) price ([Day], [Price])
            JOIN [FundValuations] valuation ON valuation.[ManagedFundId] = @fund AND valuation.[ValuationDate] = price.[Day]
            JOIN [UnitPricingSettings] settings ON settings.[ManagedFundId] = @fund;
            """);

    /// <summary>What MF9 stored, with the units on issue of each day.</summary>
    private Task AddAttributionsAsync() =>
        InFundAsync("""
            DECLARE @days TABLE ([Day] date, [Units] decimal(18, 8), [Taxable] decimal(28, 8), [Imputation] decimal(19, 2), [ForeignTax] decimal(19, 2));
            INSERT INTO @days VALUES ('1999-12-29', 1000000, 5000, 350, 0), ('1999-12-30', 1000000, -800, 0, 0), ('1999-12-31', 800000, 300, 0, 400),
                ('2000-01-02', 800000, 80, 0, 0), ('2000-03-29', 800000, 7920, 600, 1000);
            INSERT INTO [FundIncomes] ([TenantId], [ManagedFundId], [IncomeDate], [TaxYear], [DaysInTaxYear], [FundValuationId], [AssessableIncome],
                [Deductions], [NetAmount], [TaxableAmount], [NotIncomeAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [IncompleteLines],
                [ValuationRunId], [WorkedOutAt])
            SELECT @tenant, @fund, [Day], 2000, 366, valuation.[Id], [Taxable], 0, [Taxable], [Taxable], 0, [Imputation], [ForeignTax], 1, 0,
                valuation.[ValuationRunId], valuation.[ValuedAt]
            FROM @days JOIN [FundValuations] valuation ON valuation.[ManagedFundId] = @fund AND valuation.[ValuationDate] = [Day];
            INSERT INTO [FundAttributions] ([TenantId], [ManagedFundId], [AttributionDate], [TaxYear], [FundIncomeId], [UnitsOnIssue], [TaxableAmount],
                [AttributedAmount], [UnattributedAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [LineCount], [ValuationRunId], [AttributedAt])
            SELECT @tenant, @fund, [Day], 2000, income.[Id], [Units], [Taxable], [Taxable], 0, [Imputation], [ForeignTax], 1, 0, income.[ValuationRunId],
                income.[WorkedOutAt]
            FROM @days JOIN [FundIncomes] income ON income.[ManagedFundId] = @fund AND income.[IncomeDate] = [Day];
            """);

    public Task AddAppliedQuarterAsync(int quarter, DateOnly from, DateOnly to, DateOnly appliedDay, decimal price) =>
        InFundAsync($"""
            DECLARE @run int = (SELECT MIN([Id]) FROM [ValuationRuns] WHERE [TenantId] = @tenant);
            INSERT INTO [FundTaxQuarters] ([PublicId], [TenantId], [ManagedFundId], [TaxYear], [Quarter], [FromDate], [ToDate], [Status], [Complete],
                [AttributedAmount], [AppliedDay], [Price], [AppliedAt], [AppliedRunId], [UnitsCancelled], [UnitsIssued], [TaxPayable], [PaymentStatus],
                [WorkedOutRunId], [WorkedOutAt], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @tenant, @fund, 2000, {quarter}, '{Text(from)}', '{Text(to)}', 2, 1, 0, '{Text(appliedDay)}', {Number(price)},
                SYSDATETIMEOFFSET(), @run, 0, 0, 0, 0, @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
            """);

    /// <summary>The fund is valued, priced, dealt and attributed through <paramref name="day"/>, unless told otherwise.</summary>
    public Task SetThroughAsync(DateOnly day, DateOnly? dealt = null, DateOnly? attributed = null) =>
        InFundAsync($"""
            UPDATE [ManagedFunds] SET [ValuedThrough] = '{Text(day)}', [PricedThrough] = '{Text(day)}', [IncomeThrough] = '{Text(day)}',
                [DealtThrough] = '{Text(dealt ?? day)}', [AttributedThrough] = '{Text(attributed ?? day)}'
            WHERE [Id] = @fund;
            """);

    /// <summary>Runs SQL with the ids of the fund and of its Tenant in <c>@fund</c> and <c>@tenant</c>.</summary>
    public Task InFundAsync(string sql) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == FundId).Select(row => row.Id).SingleAsync();
        var statement = $"DECLARE @fund int = {id}, @tenant int = {Fund.Tenant.Id};\n{sql}";
        return await db.Database.ExecuteSqlRawAsync(statement);
    });

    private static string Text(DateOnly day) => PricingErrorHttp.Text(day);

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The routes of the fund update of a managed fund (docs/features/fund-update.md §8).</summary>
internal static class FundUpdateHttp
{
    public static string ReturnsPath(Guid fundId, string query = "") => $"{FundHttp.Path}/{fundId}/returns{query}";

    public static string SettingsPath(Guid fundId) => $"{FundHttp.Path}/{fundId}/fund-update-settings";

    /// <summary>The settings of the example, on days of the past, with the fields of <paramref name="with"/> added or replaced.</summary>
    public static Dictionary<string, object?> SettingsBody(object? with = null) => FundUnitHttp.With(
        new Dictionary<string, object?>
        {
            ["schemeName"] = "Demo Wealth Investment Funds",
            ["description"] = "The North Balanced Fund invests in a mix of shares, listed property and cash.",
            ["riskProfileUrl"] = "https://demowealth.example.test/risk-profile",
            ["offerRegisterUrl"] = "https://disclose-register.example.test/offers/NBF",
            ["currencyHedging"] = null,
            ["notes"] = null,
            ["keyPersonnel"] = new object[]
            {
                new
                {
                    name = "Rua Example",
                    position = "Chief investment officer",
                    positionSince = "1998-10-01",
                    otherPosition = new { title = "Portfolio manager", organisation = "Sample Asset Management Limited", months = 52, current = false }
                },
                new { name = "Kit Example", position = "Senior investment analyst", positionSince = "1999-02-01", otherPosition = (object?)null }
            },
            ["statedRiskCategory"] = null,
            ["preparedUnderActStated"] = false
        },
        with);

    public static Task<HttpResponseMessage> PutSettingsAsync(string? accessToken, Guid fundId, Dictionary<string, object?> body) =>
        TenantHttp.Send(HttpMethod.Put, SettingsPath(fundId), accessToken, body);

    public static string MixesPath(Guid fundId, Guid? mixId = null) =>
        $"{FundHttp.Path}/{fundId}/target-investment-mixes{(mixId is { } id ? $"/{id}" : "")}";

    /// <summary>The first target mix of the example.</summary>
    public static readonly (string Category, decimal Percent)[] TargetMix =
    [
        ("CashAndCashEquivalents", 10m), ("InternationalFixedInterest", 5m), ("AustralasianEquities", 45m), ("InternationalEquities", 30m),
        ("ListedProperty", 10m)
    ];

    public static Dictionary<string, object?> MixBody(object? with = null, params (string Category, decimal Percent)[] rows) => FundUnitHttp.With(
        new Dictionary<string, object?>
        {
            ["rows"] = (rows.Length == 0 ? TargetMix : rows).Select(row => new { category = row.Category, percent = row.Percent }).ToList()
        },
        with);

    public static Task<HttpResponseMessage> PostMixAsync(string? accessToken, Guid fundId, Dictionary<string, object?> body) =>
        TenantHttp.Send(HttpMethod.Post, MixesPath(fundId), accessToken, body);

    public static async Task<Guid> AddMixAsync(string accessToken, Guid fundId, Dictionary<string, object?>? body = null) =>
        (await FundHttp.JsonAsync(await PostMixAsync(accessToken, fundId, body ?? MixBody()), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    public static Task<HttpResponseMessage> GetAsync(string? accessToken, string path) => TenantHttp.Send(HttpMethod.Get, path, accessToken);
}
