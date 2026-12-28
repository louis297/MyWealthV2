using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund units §6: the pricing settings, the unit register and the unit prices, the unit of a fund and its
/// Instrument, and the three counts of a valuation run (script 0106).</summary>
[Parallelizable]
public class FundUnitsSchemaTests
{
    private const string Script = "0106_fund_units.sql";

    [Test]
    public void SchemaDirectory_Includes0106Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    /// <summary>§6: every FK is RESTRICT.</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        (await RunAsync("""
            SELECT STRING_AGG(CONVERT(nvarchar(max), [name]), N',') WITHIN GROUP (ORDER BY [name]) FROM sys.foreign_keys
            WHERE (OBJECT_NAME([parent_object_id]) IN (N'UnitPricingSettings', N'UnitRegisterLines', N'UnitPrices')
                   OR [name] = N'FK_Instruments_ManagedFunds_TenantId_ManagedFundId')
              AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_Instruments_ManagedFunds_TenantId_ManagedFundId",
            "FK_UnitPrices_FundValuations_TenantId_FundValuationId",
            "FK_UnitPrices_ManagedFunds_TenantId_ManagedFundId",
            "FK_UnitPrices_Tenants_TenantId",
            "FK_UnitPrices_UnitPricingSettings_TenantId_UnitPricingSettingsId",
            "FK_UnitPrices_Users_TenantId_DecidedByUserId",
            "FK_UnitPrices_Users_TenantId_StatedByUserId",
            "FK_UnitPrices_ValuationRuns_TenantId_ValuationRunId",
            "FK_UnitPricingSettings_ManagedFunds_TenantId_ManagedFundId",
            "FK_UnitPricingSettings_Tenants_TenantId",
            "FK_UnitRegisterLines_Accounts_TenantId_AccountId",
            "FK_UnitRegisterLines_DealingInstructions_TenantId_DealingInstructionId",
            "FK_UnitRegisterLines_FundTaxLines_TenantId_FundTaxLineId",
            "FK_UnitRegisterLines_ManagedFunds_TenantId_ManagedFundId",
            "FK_UnitRegisterLines_PricingErrorCompensationLines_TenantId_PricingErrorCompensationLineId",
            "FK_UnitRegisterLines_Tenants_TenantId",
            "FK_UnitRegisterLines_Transactions_TenantId_TransactionId"
        }));
    }

    [Test]
    public async Task AFund_HasALaunchPrice_BeforeItIsPricedThroughADay()
    {
        (await RunAsync($"{Fund()} SELECT CASE WHEN [LaunchPrice] IS NULL AND [PricedThrough] IS NULL THEN 1 ELSE 0 END FROM [ManagedFunds] WHERE [Id] = @fund;"))
            .ShouldBe(1);
        (await RunAsync($"""
            {Fund()}
            UPDATE [ManagedFunds] SET [LaunchPrice] = 1.23456789, [PricedThrough] = '2027-02-03' WHERE [Id] = @fund;
            SELECT CONCAT([LaunchPrice], N' ', CONVERT(nvarchar(10), [PricedThrough], 23)) FROM [ManagedFunds] WHERE [Id] = @fund;
            """)).ShouldBe("1.23456789 2027-02-03");
        await ShouldViolate($"{Fund()} UPDATE [ManagedFunds] SET [LaunchPrice] = 0 WHERE [Id] = @fund;", 547, "CK_ManagedFunds_LaunchPrice");
        await ShouldViolate(
            $"{Fund()} UPDATE [ManagedFunds] SET [PricedThrough] = '2027-02-03' WHERE [Id] = @fund;", 547, "CK_ManagedFunds_PricedThrough");
    }

    /// <summary>§5: a fund has at most one unit; an Instrument that is no unit names no fund, and there are many.</summary>
    [Test]
    public async Task AFund_HasOneUnitInstrument()
    {
        (await RunAsync($"{Fund()}{Unit("NBF")} SELECT COUNT(*) FROM [Instruments] WHERE [ManagedFundId] = @fund;")).ShouldBe(1);
        (await RunAsync($"{Fund()} SELECT COUNT(*) FROM [Instruments] WHERE [TenantId] = @a_tenant AND [ManagedFundId] IS NULL;")).ShouldBe(2);
        await ShouldViolate($"{Fund()}{Unit("NBF")}{Unit("NBG")}", 2601, "UX_Instruments_ManagedFundId");
    }

    [Test]
    public async Task ARunThatNamesNoUnitCount_HasThreeZeros()
    {
        (await RunAsync($"""
            {World()}
            SELECT CONCAT([AccountsWaiting], [UnitPricesPublished], [UnitPricesHeld]) FROM [ValuationRuns] WHERE [Id] = @run;
            """)).ShouldBe("000");
    }

    [TestCase("[AccountsWaiting] = -1")]
    [TestCase("[UnitPricesPublished] = -1")]
    [TestCase("[UnitPricesHeld] = -1")]
    public Task AUnitCountBelowZero_Violates(string set) =>
        ShouldViolate($"{World()} UPDATE [ValuationRuns] SET {set} WHERE [Id] = @run;", 547, "CK_ValuationRuns_UnitCounts");

    /// <summary>R10, R11: one first row, and one row per first day, of each fund.</summary>
    [Test]
    public async Task AFund_HasOneFirstRowOfSettings_AndOnePerFirstDay()
    {
        (await RunAsync($"""
            {Fund()}{Settings()}{Settings("'2027-07-01'")}{Settings("'2027-08-01'")}
            SELECT COUNT(*) FROM [UnitPricingSettings] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(3);
        await ShouldViolate($"{Fund()}{Settings()}{Settings()}", 2601, "UX_UnitPricingSettings_ManagedFundId_First");
        await ShouldViolate(
            $"{Fund()}{Settings("'2027-07-01'")}{Settings("'2027-07-01'")}", 2601, "UX_UnitPricingSettings_ManagedFundId_EffectiveFrom");
    }

    [TestCase("0, 4, 4, 5", "CK_UnitPricingSettings_PricingWeekdays")]
    [TestCase("128, 4, 4, 5", "CK_UnitPricingSettings_PricingWeekdays")]
    [TestCase("31, -1, 4, 5", "CK_UnitPricingSettings_PriceDecimals")]
    [TestCase("31, 9, 4, 5", "CK_UnitPricingSettings_PriceDecimals")]
    [TestCase("31, 4, -1, 5", "CK_UnitPricingSettings_UnitDecimals")]
    [TestCase("31, 4, 9, 5", "CK_UnitPricingSettings_UnitDecimals")]
    [TestCase("31, 4, 4, 0", "CK_UnitPricingSettings_PriceMoveLimitPercent")]
    [TestCase("31, 4, 4, 100.01", "CK_UnitPricingSettings_PriceMoveLimitPercent")]
    public Task SettingsOutsideTheChecks_Violate(string values, string constraint) =>
        ShouldViolate($"{Fund()}{Settings(values: values)}", 547, constraint);

    [Test]
    public async Task ARegisterLine_IssuesOrCancels_UnitsAboveZero()
    {
        (await RunAsync($"""
            {Fund()}{RegisterLine()}{RegisterLine(kind: 1, units: "0.00000001")}
            SELECT COUNT(*) FROM [UnitRegisterLines] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(2);
        await ShouldViolate($"{Fund()}{RegisterLine(kind: 2)}", 547, "CK_UnitRegisterLines_Kind");
        await ShouldViolate($"{Fund()}{RegisterLine(units: "0")}", 547, "CK_UnitRegisterLines_Units");
    }

    [TestCase(Published, "")]
    [TestCase(Launch, "")]
    [TestCase(Held, "")]
    [TestCase(Held, "[StatedNetAssetValue] = 1012560.34, [StatedPrice] = 1.0126, [StatedReason] = N'Note', [StatedByUserId] = @a_adviser, [StatedAt] = SYSDATETIMEOFFSET()")]
    [TestCase(Held, "[Status] = 1, [Price] = 1.0067, [PublishedAt] = SYSDATETIMEOFFSET(), [DecisionKind] = 0, [DecisionReason] = N'Checked', [DecidedByUserId] = @a_adviser, [DecidedAt] = SYSDATETIMEOFFSET()")]
    [TestCase(Held, "[Status] = 2, [DecisionKind] = 2, [DecisionReason] = N'No quote', [DecidedByUserId] = @a_adviser, [DecidedAt] = SYSDATETIMEOFFSET()")]
    [TestCase(Held, Approved)]
    public async Task AUnitPrice_InsideTheChecks_IsKept(string values, string set)
    {
        var update = set.Length == 0 ? "" : $"UPDATE [UnitPrices] SET {set} WHERE [ManagedFundId] = @fund;";
        (await RunAsync($"{World()}{Price(values)}{update} SELECT COUNT(*) FROM [UnitPrices] WHERE [ManagedFundId] = @fund;")).ShouldBe(1);
    }

    [TestCase("[Status] = 3", "CK_UnitPrices_")]
    [TestCase("[Basis] = 3", "CK_UnitPrices_")]
    [TestCase("[Basis] = 2", "CK_UnitPrices_StatedBasis")]
    [TestCase("[PriceDecimals] = 9", "CK_UnitPrices_PriceDecimals")]
    [TestCase("[UnitsOnIssue] = -1", "CK_UnitPrices_UnitsOnIssue")]
    [TestCase("[PreviousPrice] = NULL", "CK_UnitPrices_Previous")]
    [TestCase("[HoldReasons] = 0", "CK_UnitPrices_HoldReasons")]
    [TestCase("[HoldReasons] = 32", "CK_UnitPrices_HoldReasons")]
    [TestCase("[Price] = 1.0067", "CK_UnitPrices_Price")]
    [TestCase("[PublishedAt] = SYSDATETIMEOFFSET()", "CK_UnitPrices_Price")]
    [TestCase("[Status] = 1", "CK_UnitPrices_Price")]
    [TestCase("[Status] = 1, [Price] = 0, [PublishedAt] = SYSDATETIMEOFFSET()", "CK_UnitPrices_Price")]
    [TestCase("[StatedNetAssetValue] = 1", "CK_UnitPrices_Stated")]
    [TestCase("[StatedByUserId] = @a_adviser", "CK_UnitPrices_Stated")]
    [TestCase("[DecisionKind] = 2", "CK_UnitPrices_Decision")]
    [TestCase("[DecidedByUserId] = @a_adviser", "CK_UnitPrices_Decision")]
    [TestCase("[DecisionKind] = 3, [DecisionReason] = N'No', [DecidedByUserId] = @a_adviser, [DecidedAt] = SYSDATETIMEOFFSET()", "CK_UnitPrices_Decision")]
    [TestCase("[DecisionKind] = 1, [DecisionReason] = N'No', [DecidedByUserId] = @a_adviser, [DecidedAt] = SYSDATETIMEOFFSET()", "CK_UnitPrices_SecondPerson")]
    public Task AHeldPrice_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Price(Held)} UPDATE [UnitPrices] SET {set} WHERE [ManagedFundId] = @fund;", 547, constraint);

    /// <summary>R30: the person who stated the value does not approve it.</summary>
    [Test]
    public Task AnApproval_ByThePersonWhoStatedTheValue_Violates()
    {
        var samePerson = Approved.Replace("@a_customer", "@a_adviser", StringComparison.Ordinal);
        return ShouldViolate(
            $"{World()}{Price(Held)} UPDATE [UnitPrices] SET {samePerson} WHERE [ManagedFundId] = @fund;", 547, "CK_UnitPrices_SecondPerson");
    }

    /// <summary>R20, R35: one record per fund and day, and at most one held.</summary>
    [Test]
    public async Task AFund_HasOnePricePerDay_AndAtMostOneHeld()
    {
        await ShouldViolate($"{World()}{Price(Published)}{Price(Published)}", 2627, "UQ_UnitPrices_ManagedFundId_PriceDate");
        await ShouldViolate($"{World()}{Price(Held)}{Price(Held, day: "2027-02-04")}", 2601, "UX_UnitPrices_ManagedFundId_Held");
        (await RunAsync($"""
            {World()}{Price(Published)}{Price(Published, day: "2027-02-04")}{Price(Held, day: "2027-02-05")}
            SELECT COUNT(*) FROM [UnitPrices] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(3);
    }

    [Test]
    public async Task EfRead_KeepsTheUnitOfAFund_ItsSettings_ItsLines_AndItsPrices()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundUnitsEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {World()}{Unit("NBF")}{Settings("'2027-07-01'", "65, 6, 2, 2.5")}{RegisterLine(kind: 1, units: "12.3456")}{Price(Held)}
            UPDATE [UnitPrices] SET {Approved} WHERE [ManagedFundId] = @fund;
            UPDATE [ManagedFunds] SET [LaunchPrice] = 1.5, [PricedThrough] = '2027-02-03', [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @fund;
            UPDATE [Instruments] SET [LastModified] = SYSDATETIMEOFFSET() WHERE [ManagedFundId] = @fund;
            UPDATE [UnitPricingSettings] SET [LastModified] = SYSDATETIMEOFFSET() WHERE [ManagedFundId] = @fund;
            UPDATE [UnitPrices] SET [LastModified] = SYSDATETIMEOFFSET() WHERE [ManagedFundId] = @fund;
            SELECT @fund, @run, @valuation, @settings, @a_brokerage, @a_adviser, @a_customer;
            """)).Single();
        var (fundId, runId, valuationId) = (Convert.ToInt32(row[0]), Convert.ToInt32(row[1]), (long)row[2]);

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var fund = await context.Set<ManagedFund>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (fund.LaunchPrice, fund.PricedThrough, fund.HasUnit).ShouldBe((1.5m, new DateOnly(2027, 2, 3), true));
        var unit = await context.Set<Instrument>().IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.ManagedFundId != null);
        (unit.Symbol, unit.ManagedFundId, unit.IsFundUnit).ShouldBe(("NBF", fundId, true));

        var settings = await context.Set<UnitPricingSettings>().IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.EffectiveFrom != null);
        (settings.ManagedFundId, settings.EffectiveFrom, settings.PriceDecimals, settings.UnitDecimals, settings.PriceMoveLimitPercent)
            .ShouldBe((fundId, new DateOnly(2027, 7, 1), 6, 2, 2.5m));
        settings.PricingWeekdays.Days.ShouldBe([DayOfWeek.Monday, DayOfWeek.Sunday]);

        var line = await context.Set<UnitRegisterLine>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (line.ManagedFundId, line.AccountId, line.Date, line.Kind, line.Units)
            .ShouldBe((fundId, Convert.ToInt32(row[4]), new DateOnly(2027, 2, 1), UnitRegisterLineKind.Cancellation, 12.3456m));

        var price = await context.Set<UnitPrice>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (price.ManagedFundId, price.Date, price.Status, price.Basis).ShouldBe(
            (fundId, new DateOnly(2027, 2, 3), UnitPriceStatus.Published, UnitPriceBasis.StatedValue));
        (price.FundValuationId, price.UnitPricingSettingsId, price.ValuationRunId, price.PriceDecimals).ShouldBe(
            (valuationId, Convert.ToInt32(row[3]), runId, 4));
        (price.UnitsOnIssue, price.NetAssetValue, price.WorkedOutPrice, price.PreviousPrice, price.PreviousPriceDate).ShouldBe(
            (1_000_000m, 1_006_746.14m, 1.0067m, 1.0251m, new DateOnly(2027, 2, 2)));
        (price.HoldReasons, price.Price, price.StatedNetAssetValue, price.StatedPrice, price.StatedByUserId).ShouldBe(
            (UnitPriceHoldReasons.IncompleteValuation, 1.0126m, 1_012_560.34m, 1.0126m, Convert.ToInt32(row[5])));
        (price.DecisionKind, price.DecidedByUserId).ShouldBe((UnitPriceDecisionKind.StatedValueApproved, Convert.ToInt32(row[6])));
    }

    /// <summary>§6: no back-fill. A fund, an Instrument and a run that the script met have no unit and three counts of
    /// 0.</summary>
    [Test]
    public async Task TheRowsTheScriptMet_HaveNoUnit_AndZeroCounts()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundUnits");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(World());

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT COUNT(*) FROM [ManagedFunds] WHERE [LaunchPrice] IS NULL AND [PricedThrough] IS NULL;"))[0][0].ShouldBe(1);
        (await db.ReadAsync("SELECT COUNT(*) FROM [Instruments] WHERE [ManagedFundId] IS NOT NULL;"))[0][0].ShouldBe(0);
        (await db.ReadAsync("SELECT [AccountsWaiting] + [UnitPricesPublished] + [UnitPricesHeld] FROM [ValuationRuns];"))[0][0].ShouldBe(0);
    }

    /// <summary>Status, basis, hold reasons, price, published at, worked-out price, previous price and its day.</summary>
    private const string Published = "1, 1, 0, 1.0203, SYSDATETIMEOFFSET(), 1.0203, 1.0042, '2027-02-02'";

    private const string Launch = "1, 0, 0, 1, SYSDATETIMEOFFSET(), NULL, NULL, NULL";

    private const string Held = "0, 1, 1, NULL, NULL, 1.0067, 1.0251, '2027-02-02'";

    /// <summary>A held price whose stated value a second person approved.</summary>
    private const string Approved = """
        [Status] = 1, [Basis] = 2, [Price] = 1.0126, [PublishedAt] = SYSDATETIMEOFFSET(),
        [StatedNetAssetValue] = 1012560.34, [StatedPrice] = 1.0126, [StatedReason] = N'Note', [StatedByUserId] = @a_adviser,
        [StatedAt] = SYSDATETIMEOFFSET(), [DecisionKind] = 1, [DecisionReason] = N'Note', [DecidedByUserId] = @a_customer, [DecidedAt] = SYSDATETIMEOFFSET()
        """;

    /// <summary>A tenant with a fund (<c>@fund</c>).</summary>
    private static string Fund() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="Fund"/> with a run (<c>@run</c>) and a fund valuation (<c>@valuation</c>).</summary>
    private static string World() => $"""
        {Fund()}
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-02-04', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-02-03', 'NZD', 1006746.14, 0, 1006746.14, 0, 1, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        DECLARE @settings int;

        """;

    private static string Unit(string symbol) => $"""

        INSERT INTO [Instruments] ([PublicId], [TenantId], [ManagedFundId], [Symbol], [Name], [QuoteCurrency], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, N'{symbol}', N'Fund', 'NZD', SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A row of settings: the weekdays, the decimals of a price and of a unit, and the move limit.</summary>
    private static string Settings(string effectiveFrom = "NULL", string values = "31, 4, 4, 5") => $"""

        INSERT INTO [UnitPricingSettings]
            ([PublicId], [TenantId], [ManagedFundId], [EffectiveFrom], [PricingWeekdays], [PriceDecimals], [UnitDecimals], [PriceMoveLimitPercent],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, {effectiveFrom}, {values}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A line of the register, with the instruction it names (script 0107).</summary>
    private static string RegisterLine(int kind = 0, string units = "40000") => $"""

        INSERT INTO [DealingInstructions]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [Kind], [RequestedAmount], [PricingDay], [FirstPricingDay], [CutOffAt], [Status],
             [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, 0, 1, '2027-02-01', '2027-02-01', '2027-02-02T02:00:00Z', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        INSERT INTO [UnitRegisterLines]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Kind], [Units], [RecordedAt], [Reason], [DealingInstructionId], [TransactionId])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, '2027-02-01', {kind}, {units}, SYSDATETIMEOFFSET(), 0, SCOPE_IDENTITY(), @a_buy);

        """;

    /// <summary>A unit price of <see cref="World"/>, with the first row of settings of the fund.</summary>
    private static string Price(string values, string day = "2027-02-03") => $"""

        IF NOT EXISTS (SELECT 1 FROM [UnitPricingSettings] WHERE [ManagedFundId] = @fund AND [EffectiveFrom] IS NULL)
        BEGIN
            {Settings()}
        END;
        SELECT @settings = [Id] FROM [UnitPricingSettings] WHERE [ManagedFundId] = @fund AND [EffectiveFrom] IS NULL;
        INSERT INTO [UnitPrices]
            ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [FundValuationId], [UnitPricingSettingsId], [PriceDecimals], [UnitsOnIssue],
             [NetAssetValue], [ValuationRunId], [WorkedOutAt], [Created], [CreatedBy],
             [Status], [Basis], [HoldReasons], [Price], [PublishedAt], [WorkedOutPrice], [PreviousPrice], [PreviousPriceDate])
        VALUES (NEWID(), @a_tenant, @fund, '{day}', @valuation, @settings, 4, 1000000, 1006746.14, @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(),
                N'test', {values});

        """;

    private static async Task ShouldViolate(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(number);
    }

    /// <summary>Runs <paramref name="statement"/> on the schema test database, then rolls back.</summary>
    private static async Task<object?> RunAsync(string statement)
    {
        await using var connection = new SqlConnection(SchemaDatabaseSetup.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = statement;
            return await command.ExecuteScalarAsync();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
