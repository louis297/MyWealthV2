using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund valuation §6: the <c>FundValuations</c> and <c>FundValuationLines</c> tables, the day a fund is valued
/// through, and the five counts of a valuation run (script 0105).</summary>
[Parallelizable]
public class FundValuationsSchemaTests
{
    private const string Script = "0105_fund_valuations.sql";

    [Test]
    public void SchemaDirectory_Includes0105Script()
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
            WHERE OBJECT_NAME([parent_object_id]) IN (N'FundValuations', N'FundValuationLines')
              AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_FundValuationLines_Accounts_TenantId_AccountId",
            "FK_FundValuationLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId",
            "FK_FundValuationLines_Currencies_Currency",
            "FK_FundValuationLines_DealingSettlements_TenantId_DealingSettlementId",
            "FK_FundValuationLines_FundExpenses_TenantId_FundExpenseId",
            "FK_FundValuationLines_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_FundValuationLines_FundValuations_TenantId_FundValuationId",
            "FK_FundValuationLines_PricingErrors_TenantId_PricingErrorId",
            "FK_FundValuationLines_StoredValuations_TenantId_StoredValuationId",
            "FK_FundValuationLines_Tenants_TenantId",
            "FK_FundValuations_Currencies_BaseCurrency",
            "FK_FundValuations_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundValuations_Tenants_TenantId",
            "FK_FundValuations_ValuationRuns_TenantId_ValuationRunId"
        }));
    }

    /// <summary>The lines of a day are read by their fund valuation, which the two filtered keys cannot serve.</summary>
    [Test]
    public async Task TheLinesOfAFundValuation_HaveAnIndexWithNoFilter()
    {
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.indexes i
            JOIN sys.index_columns c ON c.[object_id] = i.[object_id] AND c.[index_id] = i.[index_id] AND c.[key_ordinal] = 1
            WHERE i.[object_id] = OBJECT_ID(N'FundValuationLines') AND i.[has_filter] = 0
              AND COL_NAME(c.[object_id], c.[column_id]) = N'FundValuationId';
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AFund_StartsWithNoDayValued_AndKeepsTheDayItWasValuedThrough()
    {
        (await RunAsync($"{World()} SELECT CASE WHEN [ValuedThrough] IS NULL THEN 1 ELSE 0 END FROM [ManagedFunds] WHERE [Id] = @fund;"))
            .ShouldBe(1);
        (await RunAsync($"""
            {World()}
            UPDATE [ManagedFunds] SET [ValuedThrough] = '2027-02-03' WHERE [Id] = @fund;
            SELECT CONVERT(nvarchar(10), [ValuedThrough], 23) FROM [ManagedFunds] WHERE [Id] = @fund;
            """)).ShouldBe("2027-02-03");
    }

    /// <summary>§6: the five counts of an existing run are 0.</summary>
    [Test]
    public async Task ARunThatNamesNoFundCount_HasFiveZeros()
    {
        (await RunAsync($"""
            {World()}
            SELECT CONCAT([FundsProcessed], [FundsFailed], [FundsWaiting], [FundDaysValued], [FundDaysIncomplete])
            FROM [ValuationRuns] WHERE [Id] = @run;
            """)).ShouldBe("00000");
    }

    [TestCase("[FundsProcessed] = -1")]
    [TestCase("[FundsFailed] = -1")]
    [TestCase("[FundsWaiting] = -1")]
    [TestCase("[FundDaysValued] = -1")]
    [TestCase("[FundDaysIncomplete] = -1")]
    [TestCase("[FundDaysValued] = 2, [FundDaysIncomplete] = 3")]
    public Task FundCountsOutsideTheCheck_Violate(string set) =>
        ShouldViolate($"{World()} UPDATE [ValuationRuns] SET {set} WHERE [Id] = @run;", 547, "CK_ValuationRuns_FundCounts");

    [Test]
    public async Task ACompleteDay_WithAnAccountLineAndADividendLine_Inserts()
    {
        (await RunAsync($"""
            {World()}{Valuation()}
            {Line()}
            {Line(kind: 1, stored: "NULL", entitlement: "@entitlement", currency: "USD", amount: "1224", fx: Rate, value: "2024.13")}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [FundValuationId] = @valuation;
            """)).ShouldBe(2);
    }

    /// <summary>R14: an incomplete day is stored, and a line with no rate has no value.</summary>
    [Test]
    public async Task AnIncompleteDay_WithALineWithNoRate_AndOneWithAStaleRate_Inserts()
    {
        (await RunAsync($"""
            {World()}{Valuation(complete: 0, incompleteLines: 2)}
            {Line(status: 1, value: "NULL")}
            {Line(kind: 1, stored: "NULL", entitlement: "@entitlement", status: 2, fx: Rate, value: "NULL")}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [FundValuationId] = @valuation AND [Value] IS NULL;
            """)).ShouldBe(2);
    }

    /// <summary>R18: one fund valuation per fund and day.</summary>
    [Test]
    public Task ASecondFundValuation_OfOneFundAndDay_ViolatesTheKey() =>
        ShouldViolate($"{World()}{Valuation()}{Valuation(variable: "second")}", 2627, "UQ_FundValuations_ManagedFundId_ValuationDate");

    [Test]
    public async Task TheNextDay_AndAnotherFundOnTheSameDay_Insert()
    {
        (await RunAsync($"""
            {World()}{Valuation()}{Valuation(day: "2027-02-04", variable: "next")}{Fund("Other", "other")}{Valuation(fund: "@other", variable: "theirs")}
            SELECT COUNT(*) FROM [FundValuations] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(3);
    }

    [TestCase("100", "10", "100", 1, 0, "CK_FundValuations_NetAssetValue")]
    [TestCase("100", "-10", "110", 1, 0, "CK_FundValuations_Liabilities")]
    [TestCase("100", "0", "100", 1, 1, "CK_FundValuations_Complete")]
    [TestCase("100", "0", "100", 0, 0, "CK_FundValuations_Complete")]
    [TestCase("100", "0", "100", 0, -1, "CK_FundValuations_Complete")]
    public Task AFundValuationOutsideTheChecks_Violates(
        string assets, string liabilities, string netAssetValue, int complete, int incompleteLines, string constraint) =>
        ShouldViolate($"{World()}{Valuation(assets, liabilities, netAssetValue, complete, incompleteLines)}", 547, constraint);

    [TestCase(0, "NULL", "NULL")]
    [TestCase(0, "NULL", "@entitlement")]
    [TestCase(0, "@stored", "@entitlement")]
    [TestCase(1, "NULL", "NULL")]
    [TestCase(1, "@stored", "NULL")]
    [TestCase(1, "@stored", "@entitlement")]
    public Task ALineWhoseSourceDoesNotFitItsKind_Violates(int kind, string stored, string entitlement) =>
        ShouldViolate($"{World()}{Valuation()}{Line(kind, stored, entitlement)}", 547, "CK_FundValuationLines_Source");

    [TestCase(-1)]
    [TestCase(2)]
    public Task AnUnknownKind_Violates(int kind) =>
        ShouldViolate($"{World()}{Valuation()}{Line(kind)}", 547, "CK_FundValuationLines_");

    [TestCase(3, "NULL", "CK_FundValuationLines_Status")]
    [TestCase(0, "NULL", "CK_FundValuationLines_Value")]
    [TestCase(1, "100", "CK_FundValuationLines_Value")]
    [TestCase(2, "100", "CK_FundValuationLines_Value")]
    public Task AValueThatDoesNotFitTheStatus_Violates(int status, string value, string constraint) =>
        ShouldViolate($"{World()}{Valuation()}{Line(status: status, value: value)}", 547, constraint);

    [TestCase("1.6537, NULL, NULL")]
    [TestCase("NULL, '2027-02-03', NULL")]
    [TestCase("1.6537, '2027-02-03', NULL")]
    public Task PartOfARateRow_Violates(string fx) =>
        ShouldViolate($"{World()}{Valuation()}{Line(fx: fx)}", 547, "CK_FundValuationLines_Fx");

    [Test]
    public Task AnAmountBelowZero_Violates() =>
        ShouldViolate($"{World()}{Valuation()}{Line(amount: "-1", value: "-1")}", 547, "CK_FundValuationLines_Amount");

    /// <summary>§5: a stored valuation and an entitlement have at most one line in one fund valuation.</summary>
    [Test]
    public async Task ASource_IsOnALineOnceInADay_AndAgainOnAnother()
    {
        await ShouldViolate($"{World()}{Valuation()}{Line()}{Line()}", 2601, "UX_FundValuationLines_FundValuationId_StoredValuationId");
        var dividend = Line(kind: 1, stored: "NULL", entitlement: "@entitlement");
        await ShouldViolate(
            $"{World()}{Valuation()}{dividend}{dividend}", 2601, "UX_FundValuationLines_FundValuationId_CorporateActionEntitlementId");
        (await RunAsync($"""
            {World()}{Valuation()}{dividend}{Valuation(day: "2027-02-04", variable: "next")}
            {dividend.Replace("@valuation", "@next", StringComparison.Ordinal)}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [CorporateActionEntitlementId] = @entitlement;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task EfRead_KeepsAFundValuationWithItsLines_TheDayOfTheFund_AndTheCountsOfTheRun()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundValuationsEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {World()}{Valuation(complete: 0, incompleteLines: 1)}
            {Line(currency: "USD", amount: "60.47", fx: Rate, value: "100")}
            {Line(kind: 1, stored: "NULL", entitlement: "@entitlement", currency: "USD", amount: "1224", status: 1, value: "NULL")}
            UPDATE [ManagedFunds] SET [ValuedThrough] = '2027-02-03', [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @fund;
            UPDATE [ValuationRuns] SET [FundsProcessed] = 5, [FundsFailed] = 1, [FundsWaiting] = 2, [FundDaysValued] = 4, [FundDaysIncomplete] = 3,
                [LastModified] = SYSDATETIMEOFFSET()
            WHERE [Id] = @run;
            SELECT @valuation, @fund, @run, @account, @stored, @entitlement;
            """)).Single();
        var (fundId, runId, accountId) = (Convert.ToInt32(row[1]), Convert.ToInt32(row[2]), Convert.ToInt32(row[3]));

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var valuation = await context.Set<FundValuation>().IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines).SingleAsync();
        (valuation.Id, valuation.ManagedFundId, valuation.Date, valuation.BaseCurrency, valuation.ValuationRunId)
            .ShouldBe(((long)row[0], fundId, new DateOnly(2027, 2, 3), "NZD", runId));
        (valuation.Assets, valuation.Liabilities, valuation.NetAssetValue, valuation.Complete, valuation.IncompleteLines)
            .ShouldBe((100m, 0m, 100m, false, 1));
        var account = valuation.Lines.Single(line => line.Kind == FundValuationLineKind.Account);
        (account.AccountId, account.StoredValuationId, account.CorporateActionEntitlementId, account.Currency, account.Amount)
            .ShouldBe((accountId, (long)row[4], null, "USD", 60.47m));
        (account.Status, account.FxRate, account.FxDate, account.FxSource, account.Value)
            .ShouldBe((FundValuationLineStatus.Counted, 1.6537m, new DateOnly(2027, 2, 3), "Frankfurter", 100m));
        var dividend = valuation.Lines.Single(line => line.Kind == FundValuationLineKind.DividendReceivable);
        (dividend.StoredValuationId, dividend.CorporateActionEntitlementId, dividend.Status, dividend.FxRate, dividend.Value)
            .ShouldBe((null, (long)row[5], FundValuationLineStatus.NoRate, null, null));

        (await context.Set<ManagedFund>().IgnoreQueryFilters().AsNoTracking().SingleAsync(fund => fund.Id == fundId))
            .ValuedThrough.ShouldBe(new DateOnly(2027, 2, 3));
        var run = await context.ValuationRuns.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == runId);
        (run.FundsProcessed, run.FundsFailed, run.FundsWaiting, run.FundDaysValued, run.FundDaysIncomplete).ShouldBe((5, 1, 2, 4, 3));
    }

    /// <summary>§6: no back-fill. A fund and a run that the script met have no day valued and five counts of 0.</summary>
    [Test]
    public async Task TheRowsTheScriptMet_HaveNoDayValued_AndZeroCounts()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundValuations");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"{ScratchSchemaDatabase.TenantRows("a", "beforenav")}{Fund()}{Run}");

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT COUNT(*) FROM [ManagedFunds] WHERE [ValuedThrough] IS NULL;"))[0][0].ShouldBe(1);
        (await db.ReadAsync("""
            SELECT [FundsProcessed] + [FundsFailed] + [FundsWaiting] + [FundDaysValued] + [FundDaysIncomplete] FROM [ValuationRuns];
            """))[0][0].ShouldBe(0);
    }

    private const string Rate = "1.6537, '2027-02-03', N'Frankfurter'";

    private const string Run = """

        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-02-04', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();

        """;

    private static string Fund(string name = "Fund", string variable = "fund") => $"""

        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'{name}', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    /// <summary>A tenant with a fund (<c>@fund</c>), its account (<c>@account</c>), a run (<c>@run</c>), a stored valuation of
    /// the account (<c>@stored</c>) and a dividend entitlement of it (<c>@entitlement</c>).</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}{Fund()}{Run}
        INSERT INTO [Accounts]
            ([PublicId], [TenantId], [ManagedFundId], [Name], [Type], [CustodyMode], [Status], [Currency], [DepositReference], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, N'Fund USD', 2, 1, 0, 'USD', 'K7M3Q9PXB', SYSDATETIMEOFFSET(), N'test');
        DECLARE @account int = SCOPE_IDENTITY();
        INSERT INTO [StoredValuations]
            ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount], [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @account, '2027-02-03', 'USD', 100, 0, 100, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @stored bigint = SCOPE_IDENTITY();
        INSERT INTO [CorporateActions]
            ([PublicId], [TenantId], [InstrumentId], [Kind], [AmountPerShare], [TaxSource], [ImputationCreditPerShare], [ForeignTaxRatePercent],
             [ExDate], [Origin], [Status], [EffectiveAt], [ElectionStatus], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_instrument, 3, 0.72, 1, 0, 15, '2027-02-03', 0, 1, SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @action int = SCOPE_IDENTITY();
        INSERT INTO [CorporateActionEntitlements]
            ([TenantId], [CorporateActionId], [AccountId], [Status], [EntitledQuantity], [GrossAmount], [ImputationCredit], [ForeignTax])
        VALUES (@a_tenant, @action, @account, 0, 2000, 1440, 0, 216);
        DECLARE @entitlement bigint = SCOPE_IDENTITY();

        """;

    private static string Valuation(
        string assets = "100",
        string liabilities = "0",
        string netAssetValue = "100",
        int complete = 1,
        int incompleteLines = 0,
        string day = "2027-02-03",
        string fund = "@fund",
        string variable = "valuation") => $"""

        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, {fund}, '{day}', 'NZD', {assets}, {liabilities}, {netAssetValue}, {complete}, {incompleteLines}, @run, SYSDATETIMEOFFSET());
        DECLARE @{variable} bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line of <c>@valuation</c>: the stored valuation of the account, counted, unless told otherwise.</summary>
    private static string Line(
        int kind = 0,
        string stored = "@stored",
        string entitlement = "NULL",
        string currency = "NZD",
        string amount = "100",
        int status = 0,
        string fx = "NULL, NULL, NULL",
        string value = "100") => $"""

        INSERT INTO [FundValuationLines]
            ([TenantId], [FundValuationId], [Kind], [AccountId], [StoredValuationId], [CorporateActionEntitlementId], [Currency], [Amount], [Status],
             [FxRate], [FxDate], [FxSource], [Value])
        VALUES (@a_tenant, @valuation, {kind}, @account, {stored}, {entitlement}, '{currency}', {amount}, {status}, {fx}, {value});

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
