using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund income §6: the tax settings of a fund, its income of a day with the lines, and what the managed funds, the stored
/// valuation lines and the runs gain (script 0110).</summary>
[Parallelizable]
public class FundIncomeSchemaTests
{
    private const string Script = "0110_fund_income.sql";

    [Test]
    public void SchemaDirectory_Includes0110Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    /// <summary>§6: every FK is RESTRICT, the one of the last PIE day too (fund-limits §6).</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        (await RunAsync("""
            SELECT STRING_AGG(CONVERT(nvarchar(max), [name]), N',') WITHIN GROUP (ORDER BY [name]) FROM sys.foreign_keys
            WHERE ([name] LIKE N'FK[_]FundTaxSettings%' OR [name] LIKE N'FK[_]FundIncome%')
                AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_FundIncomeLines_Accounts_TenantId_AccountId",
            "FK_FundIncomeLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId",
            "FK_FundIncomeLines_Currencies_Currency",
            "FK_FundIncomeLines_FundChargeAccruals_TenantId_FundChargeAccrualId",
            "FK_FundIncomeLines_FundIncomes_TenantId_FundIncomeId",
            "FK_FundIncomeLines_Instruments_TenantId_InstrumentId",
            "FK_FundIncomeLines_StoredValuationLines_TenantId_StoredValuationLineId",
            "FK_FundIncomeLines_Tenants_TenantId",
            "FK_FundIncomeLines_Transactions_TenantId_TransactionId",
            "FK_FundIncomes_FundValuations_TenantId_FundValuationId",
            "FK_FundIncomes_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundIncomes_Tenants_TenantId",
            "FK_FundIncomes_ValuationRuns_TenantId_ValuationRunId",
            "FK_FundTaxSettings_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundTaxSettings_Tenants_TenantId",
            "FK_FundTaxSettings_Users_TenantId_LastDayStatedByUserId",
            "FK_FundTaxSettings_Users_TenantId_StatedByUserId"
        }));
    }

    /// <summary>R4: at most one record per fund.</summary>
    [Test]
    public async Task AFund_HasOneRowOfTaxSettings()
    {
        (await RunAsync($"{World()}{Settings()} SELECT COUNT(*) FROM [FundTaxSettings] WHERE [ManagedFundId] = @fund;")).ShouldBe(1);
        await ShouldViolate($"{World()}{Settings()}{Settings()}", 2627, "UQ_FundTaxSettings_ManagedFundId");
    }

    /// <summary>R9: a fund income exists for no day that is not valued.</summary>
    [Test]
    public async Task TheIncomeOfAFund_IsWorkedOutThroughNoDayThatIsNotValued()
    {
        (await RunAsync($"{World()}{Through("NULL", "NULL")}{Through("'2027-03-01'", "NULL")}{Through("'2027-03-01'", "'2027-03-01'")} SELECT @@ROWCOUNT;"))
            .ShouldBe(1);
        await ShouldViolate($"{World()}{Through("'2027-03-01'", "'2027-03-02'")}", 547, "CK_ManagedFunds_IncomeThrough");
        await ShouldViolate($"{World()}{Through("NULL", "'2027-03-01'")}", 547, "CK_ManagedFunds_IncomeThrough");
    }

    /// <summary>R23: one record per fund and day.</summary>
    [Test]
    public async Task ADay_HasOneIncome() =>
        await ShouldViolate($"""{World()}{Income()}{Income(variable: "second")}""", 2627, "UQ_FundIncomes_ManagedFundId_IncomeDate");

    [TestCase("[DaysInTaxYear] = 364", "CK_FundIncomes_DaysInTaxYear")]
    [TestCase("[DaysInTaxYear] = 367", "CK_FundIncomes_DaysInTaxYear")]
    [TestCase("[NetAmount] = 71", "CK_FundIncomes_NetAmount")]
    [TestCase("[IncompleteLines] = -1", "CK_FundIncomes_Complete")]
    [TestCase("[IncompleteLines] = 1", "CK_FundIncomes_Complete")]
    [TestCase("[Complete] = 0", "CK_FundIncomes_Complete")]
    public Task AnIncome_OutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Income()} UPDATE [FundIncomes] SET {set} WHERE [Id] = @income;", 547, constraint);

    [TestCase("[DaysInTaxYear] = 366")]
    [TestCase("[Complete] = 0, [IncompleteLines] = 2")]
    [TestCase("[AssessableIncome] = 10, [NetAmount] = -40, [TaxableAmount] = -41.5")]
    public async Task AnIncome_InsideTheChecks_IsTaken(string set) =>
        (await RunAsync($"{World()}{Income()} UPDATE [FundIncomes] SET {set} WHERE [Id] = @income; SELECT @@ROWCOUNT;")).ShouldBe(1);

    /// <summary>§6: each kind with the row that it names, and with each status that it allows.</summary>
    [TestCase(Holding, "0, NULL, 10")]
    [TestCase(Holding, "3, 2, NULL")]
    [TestCase(Holding, "3, 4, NULL")]
    [TestCase(Dividend, "0, NULL, 10")]
    [TestCase(Dividend, "2, 0, 10")]
    [TestCase(Dividend, "3, 2, NULL")]
    [TestCase(Interest, "0, NULL, 10")]
    [TestCase(Interest, "3, 4, NULL")]
    [TestCase(Disposal, "2, 0, 10")]
    [TestCase(Disposal, "2, 1, 10")]
    [TestCase(Disposal, "3, 2, NULL")]
    [TestCase(ManagementFee, "1, NULL, 10")]
    [TestCase(Expense, "1, NULL, 10")]
    public async Task ALine_OfItsKind_IsTaken(string source, string outcome) =>
        (await RunAsync($"{World()}{Income()}{Line(source, outcome)} SELECT COUNT(*) FROM [FundIncomeLines] WHERE [FundIncomeId] = @income;")).ShouldBe(1);

    /// <summary>§6: the kind, the status and the reason, and what a kind allows.</summary>
    [TestCase("6, @a_instrument, 4, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL", "0, NULL, 10", "CK_FundIncomeLines_")]
    [TestCase(Holding, "4, NULL, 10", "CK_FundIncomeLines_")]
    [TestCase(Holding, "1, NULL, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Holding, "2, 0, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Dividend, "1, NULL, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Interest, "2, 0, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Disposal, "0, NULL, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(ManagementFee, "0, NULL, 10", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Expense, "3, 4, NULL", "CK_FundIncomeLines_KindStatus")]
    [TestCase(Holding, "0, 0, 10", "CK_FundIncomeLines_Reason")]
    [TestCase(Dividend, "2, NULL, 10", "CK_FundIncomeLines_Reason")]
    [TestCase(Dividend, "2, 2, 10", "CK_FundIncomeLines_Reason")]
    [TestCase(Holding, "3, NULL, NULL", "CK_FundIncomeLines_Reason")]
    [TestCase(Holding, "3, 1, NULL", "CK_FundIncomeLines_Reason")]
    [TestCase(Holding, "3, 5, NULL", "CK_FundIncomeLines_Reason")]
    [TestCase(Holding, "0, NULL, NULL", "CK_FundIncomeLines_Amount")]
    [TestCase(Holding, "3, 2, 10", "CK_FundIncomeLines_Amount")]
    public Task ALine_WithAnotherOutcome_Violates(string source, string outcome, string constraint) =>
        ShouldViolate($"{World()}{Income()}{Line(source, outcome)}", 547, constraint);

    /// <summary>§6: exactly the row of its kind; kind, instrument, treatment, account, holding, entitlement, Transaction, accrual,
    /// quantity and ex day.</summary>
    [TestCase("0, @a_instrument, 4, @a_brokerage, NULL, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Source")]
    [TestCase("0, @a_instrument, 4, @a_brokerage, @holding, NULL, @a_buy, NULL, 1, NULL", "CK_FundIncomeLines_Source")]
    [TestCase("1, @a_instrument, 4, @a_brokerage, NULL, NULL, @a_buy, NULL, NULL, '2027-03-01'", "CK_FundIncomeLines_Source")]
    [TestCase("2, NULL, NULL, @a_brokerage, NULL, NULL, NULL, NULL, NULL, NULL", "CK_FundIncomeLines_Source")]
    [TestCase("4, NULL, NULL, NULL, NULL, NULL, @a_buy, NULL, NULL, NULL", "CK_FundIncomeLines_Source")]
    [TestCase("0, NULL, 4, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Instrument")]
    [TestCase("0, @a_instrument, NULL, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Instrument")]
    [TestCase("0, @a_instrument, 0, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Instrument")]
    [TestCase("0, @a_instrument, 6, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Instrument")]
    [TestCase("2, @a_instrument, 4, @a_brokerage, NULL, NULL, @a_buy, NULL, NULL, NULL", "CK_FundIncomeLines_Instrument")]
    [TestCase("0, @a_instrument, 4, NULL, @holding, NULL, NULL, NULL, 1, NULL", "CK_FundIncomeLines_Account")]
    [TestCase("4, NULL, NULL, @a_brokerage, NULL, NULL, NULL, @fee, NULL, NULL", "CK_FundIncomeLines_Account")]
    [TestCase("0, @a_instrument, 4, @a_brokerage, @holding, NULL, NULL, NULL, NULL, NULL", "CK_FundIncomeLines_Detail")]
    [TestCase("1, @a_instrument, 4, @a_brokerage, NULL, @entitlement, NULL, NULL, NULL, NULL", "CK_FundIncomeLines_Detail")]
    [TestCase("2, NULL, NULL, @a_brokerage, NULL, NULL, @a_buy, NULL, NULL, '2027-03-01'", "CK_FundIncomeLines_Detail")]
    public Task ALine_ThatNamesAnotherRow_Violates(string source, string constraint) =>
        ShouldViolate($"{World()}{Income()}{Line(source, source[0] == '4' ? "1, NULL, 10" : "0, NULL, 10")}", 547, constraint);

    /// <summary>R17, R20: a rate with its day and source or none, and no source amount only for a holding that was not valued.</summary>
    [TestCase("[FxRate] = 1.65", "CK_FundIncomeLines_Fx")]
    [TestCase("[FxRate] = 1.65, [FxDate] = '2027-03-01'", "CK_FundIncomeLines_Fx")]
    [TestCase("[SourceAmount] = NULL", "CK_FundIncomeLines_SourceAmount")]
    [TestCase("[Status] = 3, [Reason] = 4, [Amount] = NULL, [SourceAmount] = NULL", "CK_FundIncomeLines_SourceAmount")]
    [TestCase("[Status] = 3, [Reason] = 3, [Amount] = NULL", "CK_FundIncomeLines_SourceAmount")]
    [TestCase("[FxRate] = 1.65, [FxDate] = '2027-03-01', [FxSource] = N'Frankfurter'", null)]
    [TestCase("[Status] = 3, [Reason] = 3, [Amount] = NULL, [SourceAmount] = NULL", null)]
    [TestCase("[Status] = 3, [Reason] = 2, [Amount] = NULL, [SourceAmount] = NULL", null)]
    public async Task ALineOfAHolding_IsKeptInsideTheChecks(string set, string? constraint)
    {
        var statement = $"{World()}{Income()}{Line(Holding)} UPDATE [FundIncomeLines] SET {set} WHERE [FundIncomeId] = @income; SELECT @@ROWCOUNT;";
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, constraint);
    }

    /// <summary>R12 to R16: a dividend, a Transaction and an accrual is counted once, whatever the day; a holding has a row of its own
    /// each day.</summary>
    [TestCase(Dividend, "UX_FundIncomeLines_CorporateActionEntitlementId")]
    [TestCase(Interest, "UX_FundIncomeLines_TransactionId")]
    [TestCase(ManagementFee, "UX_FundIncomeLines_FundChargeAccrualId")]
    public Task ASource_IsCountedOnce(string source, string index)
    {
        var outcome = source == ManagementFee ? "1, NULL, 10" : "0, NULL, 10";
        return ShouldViolate(
            $"""{World()}{Income()}{Line(source, outcome)}{Income("2027-03-02", "second")}{Line(source, outcome, "@second")}""", 2601, index);
    }

    [Test]
    public async Task ARun_CountsTheIncome_FromZero()
    {
        (await RunAsync($"""
            {World()}
            SELECT COUNT(*) FROM [ValuationRuns] WHERE [Id] = @run AND [FundIncomeDays] = 0 AND [FundIncomeDaysIncomplete] = 0 AND [FundsIncomeWaiting] = 0;
            """)).ShouldBe(1);
        foreach (var count in new[] { "FundIncomeDays", "FundIncomeDaysIncomplete", "FundsIncomeWaiting" })
        {
            await ShouldViolate($"{World()} UPDATE [ValuationRuns] SET [{count}] = -1 WHERE [Id] = @run;", 547, "CK_ValuationRuns_FundIncomeCounts");
        }
    }

    [Test]
    public async Task EfRead_KeepsTheSettingsOfAFund_AndItsIncomeWithTheLines()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundIncomeEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {World()}{Settings()}{Through("'2027-03-01'", "'2027-03-01'")}{Income()}
            {Line(Holding, "0, NULL, 33.81147541")}{Line(Dividend, "2, 0, 2361.60")}{Line(Interest, "3, 4, NULL")}{Line(ManagementFee, "1, NULL, 30.09786301")}
            UPDATE [FundTaxSettings] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ManagedFunds] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [FundIncomeLines]
            SET [Currency] = 'USD', [SourceAmount] = 150000.00, [FxRate] = 1.65, [FxDate] = '2027-02-28', [FxSource] = N'Frankfurter',
                [OpeningValue] = 247500.00, [FairDividendRate] = 0.05
            WHERE [Kind] = 0;
            UPDATE [FundIncomeLines] SET [ImputationCredit] = 0, [ForeignTax] = 354.24 WHERE [Kind] = 1;
            SELECT @fund, @a_adviser, @run, @a_brokerage, @a_instrument, @a_buy, @valuation, @holding, @entitlement, @fee;
            """)).Single();
        var id = row.Select(Convert.ToInt64).ToArray();
        var day = new DateOnly(2027, 3, 1);

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var settings = await context.Set<FundTaxSettings>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        ((long)settings.ManagedFundId, settings.MultiRatePieFrom, (long)settings.StatedByUserId).ShouldBe((id[0], day, id[1]));
        settings.StatedAt.ShouldNotBe(default);
        settings.RowVersion.ShouldNotBeEmpty();
        (await context.Set<ManagedFund>().IgnoreQueryFilters().AsNoTracking().SingleAsync()).IncomeThrough.ShouldBe(day);

        var income = await context.Set<FundIncome>().IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines).SingleAsync();
        ((long)income.ManagedFundId, income.Date, income.TaxYear, income.DaysInTaxYear, income.FundValuationId, (long)income.ValuationRunId)
            .ShouldBe((id[0], day, 2027, 365, id[6], id[2]));
        (income.AssessableIncome, income.Deductions, income.NetAmount, income.TaxableAmount, income.NotIncomeAmount)
            .ShouldBe((120.12345678m, 50m, 70.12345678m, 68.62345678m, 5m));
        (income.ImputationCredits, income.ForeignTaxCredits, income.Complete, income.IncompleteLines).ShouldBe((1.5m, 0.25m, true, 0));

        var lines = income.Lines.OrderBy(line => line.Kind).ToList();
        lines.Select(line => (line.Kind, line.Status, line.Reason, line.Amount)).ShouldBe(
        [
            (FundIncomeLineKind.Holding, FundIncomeLineStatus.Income, null, 33.81147541m),
            (FundIncomeLineKind.Dividend, FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod, 2_361.60m),
            (FundIncomeLineKind.Interest, FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NoRate, null),
            (FundIncomeLineKind.ManagementFee, FundIncomeLineStatus.Deduction, null, 30.09786301m)
        ]);
        lines.Select(line => (line.StoredValuationLineId, line.CorporateActionEntitlementId, (long?)line.TransactionId, line.FundChargeAccrualId)).ShouldBe(
        [
            (id[7], null, null, null), (null, id[8], null, null), (null, null, id[5], null), (null, null, null, id[9])
        ]);
        ((long?)lines[0].AccountId, (long?)lines[0].InstrumentId, lines[0].Treatment, lines[0].Quantity).ShouldBe((id[3], id[4], FifTreatment.Attributing, 1m));
        (lines[0].Currency, lines[0].SourceAmount, lines[0].FxRate, lines[0].FxDate, lines[0].FxSource)
            .ShouldBe(("USD", 150_000m, 1.65m, new DateOnly(2027, 2, 28), "Frankfurter"));
        (lines[0].OpeningValue, lines[0].FairDividendRate).ShouldBe((247_500m, 0.05m));
        (lines[1].ExDay, lines[1].ImputationCredit, lines[1].ForeignTax).ShouldBe((day, 0m, 354.24m));
        (lines[3].AccountId, lines[3].InstrumentId, lines[3].Treatment, lines[3].Currency).ShouldBe((null, null, null, "NZD"));
    }

    /// <summary>§6: no back-fill. A fund and a run that the script meets have no income, and the script is applied once.</summary>
    [Test]
    public async Task AFundTheScriptMet_HasNoIncome()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundIncome");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(World());

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT COUNT(*) FROM [ManagedFunds] WHERE [IncomeThrough] IS NULL;"))[0][0].ShouldBe(1);
        (await db.ReadAsync("SELECT [FundIncomeDays] + [FundIncomeDaysIncomplete] + [FundsIncomeWaiting] FROM [ValuationRuns];"))[0][0].ShouldBe(0);
        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [FundTaxSettings]) + (SELECT COUNT(*) FROM [FundIncomes]);"))[0][0].ShouldBe(0);
    }

    /// <summary>Kind, instrument, treatment, account, holding, entitlement, Transaction, accrual, quantity and ex day.</summary>
    private const string Holding = "0, @a_instrument, 4, @a_brokerage, @holding, NULL, NULL, NULL, 1, NULL";

    private const string Dividend = "1, @a_instrument, 4, @a_brokerage, NULL, @entitlement, NULL, NULL, NULL, '2027-03-01'";
    private const string Interest = "2, NULL, NULL, @a_brokerage, NULL, NULL, @a_buy, NULL, NULL, NULL";
    private const string Disposal = "3, @a_instrument, 4, @a_brokerage, NULL, NULL, @a_buy, NULL, NULL, NULL";
    private const string ManagementFee = "4, NULL, NULL, NULL, NULL, NULL, NULL, @fee, NULL, NULL";
    private const string Expense = "5, NULL, NULL, NULL, NULL, NULL, NULL, @fee, NULL, NULL";

    /// <summary>A tenant with a fund (<c>@fund</c>), a run (<c>@run</c>), a fund valuation (<c>@valuation</c>), a line of a stored
    /// valuation (<c>@holding</c>), an entitlement (<c>@entitlement</c>) and an accrual of the management fee (<c>@fee</c>), as the
    /// schema was before the script too.</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-03-01', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-03-01', 'NZD', 1100000, 0, 1100000, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [StoredValuations]
            ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount], [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @a_brokerage, '2027-02-28', 'NZD', 10, 0, 10, 0, 1, @run, SYSDATETIMEOFFSET());
        INSERT INTO [StoredValuationLines] ([TenantId], [StoredValuationId], [InstrumentId], [Quantity], [LedgerQuantity], [Status])
        VALUES (@a_tenant, SCOPE_IDENTITY(), @a_instrument, 1, 1, 1);
        DECLARE @holding bigint = SCOPE_IDENTITY();
        INSERT INTO [CorporateActions]
            ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2027-03-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status])
        VALUES (@a_tenant, SCOPE_IDENTITY(), @a_brokerage, 0);
        DECLARE @entitlement bigint = SCOPE_IDENTITY();
        INSERT INTO [ManagementFeeRates] ([PublicId], [TenantId], [ManagedFundId], [EffectiveFrom], [RatePercent], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-03-01', 1, SYSDATETIMEOFFSET(), N'test');
        INSERT INTO [FundChargeAccruals]
            ([TenantId], [ManagedFundId], [AccrualDate], [FundValuationId], [AccruedAt], [Kind], [FundExpenseId], [ManagementFeeRateId], [Base],
             [RatePercent], [Amount], [Complete])
        VALUES (@a_tenant, @fund, '2027-03-01', @valuation, SYSDATETIMEOFFSET(), 0, NULL, SCOPE_IDENTITY(), 1100000, 1, 30.13698630, 1);
        DECLARE @fee bigint = SCOPE_IDENTITY();

        """;

    private static string Settings() => """

        INSERT INTO [FundTaxSettings] ([PublicId], [TenantId], [ManagedFundId], [MultiRatePieFrom], [StatedByUserId], [StatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-03-01', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    private static string Through(string valued, string income) =>
        $" UPDATE [ManagedFunds] SET [ValuedThrough] = {valued}, [IncomeThrough] = {income} WHERE [Id] = @fund;";

    private static string Income(string day = "2027-03-01", string variable = "income") => $"""

        INSERT INTO [FundIncomes]
            ([TenantId], [ManagedFundId], [IncomeDate], [TaxYear], [DaysInTaxYear], [FundValuationId], [AssessableIncome], [Deductions], [NetAmount],
             [TaxableAmount], [NotIncomeAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [IncompleteLines], [ValuationRunId], [WorkedOutAt])
        VALUES (@a_tenant, @fund, '{day}', 2027, 365, @valuation, 120.12345678, 50, 70.12345678, 68.62345678, 5, 1.50, 0.25, 1, 0, @run,
                SYSDATETIMEOFFSET());
        DECLARE @{variable} bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line of <paramref name="source"/> with its <paramref name="outcome"/>: the status, the reason and the amount.</summary>
    private static string Line(string source, string outcome = "0, NULL, 10", string income = "@income") => $"""

        INSERT INTO [FundIncomeLines]
            ([TenantId], [FundIncomeId], [Currency], [SourceAmount], [Kind], [InstrumentId], [Treatment], [AccountId], [StoredValuationLineId],
             [CorporateActionEntitlementId], [TransactionId], [FundChargeAccrualId], [Quantity], [ExDay], [Status], [Reason], [Amount])
        VALUES (@a_tenant, {income}, 'NZD', 10, {source}, {outcome});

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
