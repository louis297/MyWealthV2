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

/// <summary>Fund-limits §6: the checks of a fund with their lines, the limit breaches with their assessments, what the rows of a target
/// mix, the tax settings, the managed funds and the runs gain, and the catalog row (script 0114).</summary>
[Parallelizable]
public class FundLimitsSchemaTests
{
    private const string Script = "0114_fund_limits.sql";

    [Test]
    public void SchemaDirectory_Includes0114Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>§6: every FK is RESTRICT, as every tenant key is (<see cref="TenantCompositeKeysSchemaTests"/>).</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [name] FROM sys.foreign_keys
            WHERE ([name] LIKE N'FK[_]FundLimit%' OR [name] LIKE N'FK[_]FundTaxSettings%LastDay%')
                AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """);
        rows.Select(row => (string)row[0]).ShouldBe(
        [
            "FK_FundLimitBreachAssessments_FundLimitBreaches_TenantId_FundLimitBreachId",
            "FK_FundLimitBreachAssessments_Tenants_TenantId",
            "FK_FundLimitBreachAssessments_Users_TenantId_AssessedByUserId",
            "FK_FundLimitBreaches_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundLimitBreaches_Tenants_TenantId",
            "FK_FundLimitBreaches_Users_TenantId_RecordedByUserId",
            "FK_FundLimitBreaches_Users_TenantId_WithdrawnByUserId",
            "FK_FundLimitCheckLines_FundLimitBreaches_TenantId_FundLimitBreachId",
            "FK_FundLimitCheckLines_FundLimitChecks_TenantId_FundLimitCheckId",
            "FK_FundLimitCheckLines_Tenants_TenantId",
            "FK_FundLimitChecks_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId",
            "FK_FundLimitChecks_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundLimitChecks_Tenants_TenantId",
            "FK_FundLimitChecks_ValuationRuns_TenantId_ValuationRunId",
            "FK_FundTaxSettings_Users_TenantId_LastDayStatedByUserId"
        ], ignoreOrder: true);
    }

    [TestCase("[UnitsOnIssue] = -1", "CK_FundLimitChecks_Counts")]
    [TestCase("[InvestorCount] = -1", "CK_FundLimitChecks_Counts")]
    [TestCase("[InvestorsAtFivePercent] = -1", "CK_FundLimitChecks_Counts")]
    [TestCase("[InvestorsAtFivePercent] = 10", "CK_FundLimitChecks_Counts")]
    [TestCase("[UnknownPercent] = 1", "CK_FundLimitChecks_Mix")]
    public async Task ACheckOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Check()} UPDATE [FundLimitChecks] SET {set} WHERE [Id] = @check;", constraint);
    }

    /// <summary>R10, R11: a category on a range of the mix only, a measure or a reason, and a breach on a line that is outside only.</summary>
    [TestCase("[Kind] = 3, [Category] = NULL", "CK_FundLimitCheckLines_Kind")]
    [TestCase("[Category] = NULL", "CK_FundLimitCheckLines_Category")]
    [TestCase("[Category] = 10", "CK_FundLimitCheckLines_Category")]
    [TestCase("[Kind] = 1", "CK_FundLimitCheckLines_Category")]
    [TestCase("[Status] = 3", "CK_FundLimitCheckLines_Status")]
    [TestCase("[Measured] = NULL", "CK_FundLimitCheckLines_Measured")]
    [TestCase("[Status] = 2", "CK_FundLimitCheckLines_Measured")]
    [TestCase("[Status] = 2, [Measured] = NULL", "CK_FundLimitCheckLines_Measured")]
    [TestCase("[Reason] = 0", "CK_FundLimitCheckLines_Measured")]
    [TestCase("[Status] = 2, [Measured] = NULL, [Reason] = 3", "CK_FundLimitCheckLines_Measured")]
    [TestCase("[FundLimitBreachId] = @breach", "CK_FundLimitCheckLines_Breach")]
    public async Task ALineOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Measured()}{Check()}{Line()} UPDATE [FundLimitCheckLines] SET {set} WHERE [FundLimitCheckId] = @check;", constraint);
    }

    /// <summary>R16, R17: what a measured breach stores.</summary>
    [TestCase("[LimitGroup] = 2", "CK_FundLimitBreaches_LimitGroup")]
    [TestCase("[Status] = 3", "CK_FundLimitBreaches_Status")]
    [TestCase("[Kind] = NULL, [Category] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[Kind] = 3, [Category] = NULL", "CK_FundLimitBreaches_Kind")]
    [TestCase("[Title] = N'x'", "CK_FundLimitBreaches_Source")]
    [TestCase("[LastDay] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[PeakMeasured] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[PeakDistance] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[PeakDistance] = -1", "CK_FundLimitBreaches_PeakDistance")]
    [TestCase("[RecordedByUserId] = @a_adviser, [RecordedByName] = N'A'", "CK_FundLimitBreaches_Source")]
    [TestCase("[Source] = 1", "CK_FundLimitBreaches_Source")]
    [TestCase("[Source] = 2", "CK_FundLimitBreaches_Source")]
    [TestCase("[Category] = NULL", "CK_FundLimitBreaches_Category")]
    [TestCase("[Kind] = 1", "CK_FundLimitBreaches_Category")]
    [TestCase("[LastDay] = '2028-05-07'", "CK_FundLimitBreaches_LastDay")]
    [TestCase("[Status] = 1", "CK_FundLimitBreaches_EndReason")]
    [TestCase("[EndReason] = 0", "CK_FundLimitBreaches_EndReason")]
    [TestCase("[Status] = 1, [EndReason] = 2", "CK_FundLimitBreaches_EndReason")]
    [TestCase("[Status] = 2", "CK_FundLimitBreaches_Withdrawn")]
    [TestCase("[WithdrawnReason] = N'x'", "CK_FundLimitBreaches_Withdrawn")]
    public async Task AMeasuredBreachOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Measured()} UPDATE [FundLimitBreaches] SET {set} WHERE [Id] = @breach;", constraint);
    }

    [TestCase("[Title] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[Description] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[RecordedByUserId] = NULL", "CK_FundLimitBreaches_Source")]
    [TestCase("[FirstMeasured] = 1", "CK_FundLimitBreaches_Source")]
    [TestCase("[MinValue] = 1", "CK_FundLimitBreaches_Source")]
    [TestCase("[Category] = 1", "CK_FundLimitBreaches_Category")]
    [TestCase("[Status] = 1, [EndReason] = 2", "CK_FundLimitBreaches_LastDay")]
    [TestCase("[Status] = 1, [EndReason] = 0, [LastDay] = '2028-05-19'", "CK_FundLimitBreaches_EndReason")]
    [TestCase("[Status] = 2, [WithdrawnReason] = N'x', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'A'", "CK_FundLimitBreaches_Withdrawn")]
    public async Task ARecordedBreachOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Recorded()} UPDATE [FundLimitBreaches] SET {set} WHERE [Id] = @recorded;", constraint);
    }

    /// <summary>R17: a person ends a recorded breach, and may withdraw it before and after.</summary>
    [TestCase("[Status] = 1, [EndReason] = 2, [LastDay] = '2028-05-19'")]
    [TestCase("[Status] = 2, [WithdrawnReason] = N'x', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'A', [WithdrawnAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[Status] = 2, [LastDay] = '2028-05-19', [WithdrawnReason] = N'x', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'A', [WithdrawnAt] = SYSDATETIMEOFFSET()")]
    public async Task ARecordedBreach_Ends(string set)
    {
        TheScriptIsThere();
        (await RunAsync($"{World()}{Recorded()} UPDATE [FundLimitBreaches] SET {set} WHERE [Id] = @recorded; SELECT @@ROWCOUNT;")).ShouldBe(1);
    }

    [TestCase("[Outcome] = 4", "CK_FundLimitBreachAssessments_Outcome")]
    [TestCase("[ReportedOn] = '2028-05-09'", "CK_FundLimitBreachAssessments_ReportedOn")]
    public async Task AnAssessmentOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate(
            $"{World()}{Measured()}{Assessment()} UPDATE [FundLimitBreachAssessments] SET {set} WHERE [FundLimitBreachId] = @breach;", constraint);
    }

    /// <summary>R5: both ends or neither, around the percentage, and a percentage of 0 only with a range.</summary>
    [TestCase("[PercentValue] = 0", "CK_FundTargetInvestmentMixRows_PercentValue")]
    [TestCase("[PercentValue] = 101", "CK_FundTargetInvestmentMixRows_PercentValue")]
    [TestCase("[MinPercent] = 5", "CK_FundTargetInvestmentMixRows_Range")]
    [TestCase("[MaxPercent] = 100", "CK_FundTargetInvestmentMixRows_Range")]
    [TestCase("[PercentValue] = 10, [MinPercent] = 11, [MaxPercent] = 20", "CK_FundTargetInvestmentMixRows_Range")]
    [TestCase("[PercentValue] = 10, [MinPercent] = 5, [MaxPercent] = 9", "CK_FundTargetInvestmentMixRows_Range")]
    [TestCase("[PercentValue] = 100, [MinPercent] = 5, [MaxPercent] = 101", "CK_FundTargetInvestmentMixRows_Range")]
    public async Task ARangeOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Mix()} UPDATE [FundTargetInvestmentMixRows] SET {set} WHERE [FundTargetInvestmentMixId] = @mix;", constraint);
    }

    [TestCase("[PercentValue] = 0, [MinPercent] = 0, [MaxPercent] = 2")]
    [TestCase("[PercentValue] = 10, [MinPercent] = 10, [MaxPercent] = 10")]
    [TestCase("[PercentValue] = 100, [MinPercent] = 0, [MaxPercent] = 100")]
    public async Task ARangeAroundItsPercentage_IsTaken(string set)
    {
        TheScriptIsThere();
        (await RunAsync($"{World()}{Mix()} UPDATE [FundTargetInvestmentMixRows] SET {set} WHERE [FundTargetInvestmentMixId] = @mix; SELECT @@ROWCOUNT;"))
            .ShouldBe(1);
    }

    /// <summary>R24: on or after the first day, with the person who stated it.</summary>
    [TestCase("[MultiRatePieTo] = '2027-12-28', [LastDayStatedByUserId] = @a_adviser, [LastDayStatedByName] = N'A', [LastDayStatedAt] = SYSDATETIMEOFFSET()",
        "CK_FundTaxSettings_MultiRatePieTo")]
    [TestCase("[MultiRatePieTo] = '2028-12-31'", "CK_FundTaxSettings_LastDayStated")]
    [TestCase("[LastDayStatedByName] = N'A'", "CK_FundTaxSettings_LastDayStated")]
    public async Task ALastDayOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{TaxSettings()} UPDATE [FundTaxSettings] SET {set} WHERE [ManagedFundId] = @fund;", constraint);
    }

    /// <summary>R13: each count is 0 on a run that is stored without it, and never below.</summary>
    [Test]
    public async Task TheCountsOfARun_AreZeroOrMore()
    {
        TheScriptIsThere();
        (await RunAsync($"""
            {World()}
            SELECT [FundLimitChecks] + [FundLimitBreachesOpened] + [FundLimitBreachesEnded] FROM [ValuationRuns] WHERE [Id] = @run;
            """)).ShouldBe(0);
        foreach (var count in new[] { "FundLimitChecks", "FundLimitBreachesOpened", "FundLimitBreachesEnded" })
        {
            await ShouldViolate($"{World()} UPDATE [ValuationRuns] SET [{count}] = -1 WHERE [Id] = @run;", "CK_ValuationRuns_FundLimitCounts");
        }
    }

    /// <summary>R8, R10, R15: one check per fund and day, one line per limit, and one open measured breach per limit.</summary>
    [TestCase("check", "UQ_FundLimitChecks_ManagedFundId_CheckDate")]
    [TestCase("line", "UQ_FundLimitCheckLines_FundLimitCheckId_Kind_Category")]
    [TestCase("investors", "UQ_FundLimitCheckLines_FundLimitCheckId_Kind_Category")]
    [TestCase("breach", "UX_FundLimitBreaches_ManagedFundId_Kind_Category_Open")]
    public async Task ASecondOne_Violates(string what, string constraint)
    {
        TheScriptIsThere();
        var statement = what switch
        {
            "check" => Check() + Check("second"),
            "line" => Check() + Line() + Line(),
            "investors" => Check() + Line("1, NULL") + Line("1, NULL"),
            _ => Measured() + Measured("second")
        };
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(World() + statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBeOneOf(2601, 2627);
    }

    /// <summary>R15: a limit that is outside again opens another breach, and a recorded one stands beside every other.</summary>
    [Test]
    public async Task AnEndedBreach_LeavesTheLimitFree()
    {
        TheScriptIsThere();
        (await RunAsync($"""
            {World()}{Measured()}
            UPDATE [FundLimitBreaches] SET [Status] = 1, [EndReason] = 0 WHERE [Id] = @breach;
            {Measured("second")}{Recorded()}{Recorded("other")}
            SELECT COUNT(*) FROM [FundLimitBreaches] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(4);
    }

    /// <summary>§6: what EF reads and writes of each column.</summary>
    [Test]
    public async Task TheMapping_ReadsAndWritesEachColumn()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundLimitsEf");
        await db.ApplyAllAsync();
        var id = (await db.ReadAsync($"""
            {World()}{Mix()}{TaxSettings()}{Measured()}{Assessment()}{Recorded()}{Check()}{Line()}
            UPDATE [FundTargetInvestmentMixRows] SET [MinPercent] = 90, [MaxPercent] = 100;
            UPDATE [FundTaxSettings] SET [MultiRatePieTo] = '2029-03-31', [LastDayStatedByUserId] = @a_adviser, [LastDayStatedByName] = N'Alex',
                [LastDayStatedAt] = '2028-04-05T00:00:00Z';
            UPDATE [ManagedFunds] SET [LimitsCheckedThrough] = '2028-05-08';
            UPDATE [ValuationRuns] SET [FundLimitChecks] = 3, [FundLimitBreachesOpened] = 2, [FundLimitBreachesEnded] = 1;
            UPDATE [FundLimitChecks] SET [LargestInvestorPercent] = 49.2204, [MixTotal] = 872640, [UnknownPercent] = 1.25, [FundTargetInvestmentMixId] = @mix;
            UPDATE [FundLimitCheckLines] SET [Status] = 1, [FundLimitBreachId] = @breach;
            UPDATE [FundLimitBreachAssessments] SET [CorrectionSteps] = N'Sold', [PreventionSteps] = N'Reviewed', [Timeframe] = N'Soon', [ReportedOn] = '2028-05-20';
            UPDATE [FundLimitBreaches] SET [Status] = 2, [WithdrawnReason] = N'Wrong', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'Alex',
                [WithdrawnAt] = '2028-05-20T00:00:00Z' WHERE [Id] = @recorded;
            SELECT @a_tenant, @fund, @a_adviser, @run, @mix, @breach;
            """)).Single().Select(Convert.ToInt32).ToArray();

        await using var context = OpenDb(db.ConnectionString);
        var check = await context.Set<FundLimitCheck>().IgnoreQueryFilters().Include(row => row.Lines).SingleAsync();
        (check.TenantId, check.ManagedFundId, check.Date, check.UnitsOnIssue, check.InvestorCount, check.LargestInvestorPercent, check.InvestorsAtFivePercent)
            .ShouldBe((id[0], id[1], new DateOnly(2028, 5, 8), 812_400m, 9, 49.2204m, 4));
        (check.MixTotal, check.UnknownPercent, check.FundTargetInvestmentMixId, check.Complete, check.ValuationRunId)
            .ShouldBe((872_640m, 1.25m, id[4], true, id[3]));
        var line = check.Lines.Single();
        (line.TenantId, line.Kind, line.Category, line.Measured, line.Min, line.Max, line.Status, line.Reason, line.FundLimitBreachId)
            .ShouldBe((id[0], FundLimitKind.MixRange, AssetCategory.AustralasianEquities, 50.19m, 35, 50, FundLimitStatus.Outside, null, id[5]));

        var breaches = await context.Set<FundLimitBreach>().IgnoreQueryFilters().Include(row => row.Assessments).OrderBy(row => row.Id).ToListAsync();
        var (measured, recorded) = (breaches[0], breaches[1]);
        (measured.TenantId, measured.ManagedFundId, measured.Source, measured.Group, measured.Kind, measured.Category, measured.Status, measured.EndReason)
            .ShouldBe((id[0], id[1], LimitBreachSource.Measured, FundLimitGroup.InvestmentPolicy, FundLimitKind.MixRange,
                AssetCategory.AustralasianEquities, LimitBreachStatus.Open, null));
        (measured.FirstDay, measured.LastDay, measured.Min, measured.Max, measured.FirstMeasured, measured.LastMeasured, measured.PeakMeasured)
            .ShouldBe((new DateOnly(2028, 5, 8), new DateOnly(2028, 5, 11), 35, 50, 50.19m, 50.53m, 50.70m));
        (measured.PeakDistance, measured.NetAssetValueOnFirstDay).ShouldBe((0.70m, 871_159.75m));
        measured.RowVersion.Length.ShouldBe(8);
        var assessment = measured.Assessments.Single();
        (assessment.TenantId, assessment.Outcome, assessment.AwareOn, assessment.Cause, assessment.Reason, assessment.CorrectionSteps, assessment.PreventionSteps)
            .ShouldBe((id[0], LimitBreachOutcome.Material, new DateOnly(2028, 5, 10), "Rose", "Above", "Sold", "Reviewed"));
        (assessment.Timeframe, assessment.ReportedOn, assessment.AssessedByUserId, assessment.AssessedByName)
            .ShouldBe(("Soon", new DateOnly(2028, 5, 20), id[2], "Alex Admin"));
        (recorded.Source, recorded.Group, recorded.Kind, recorded.Title, recorded.Description, recorded.LastDay, recorded.RecordedByUserId, recorded.RecordedByName)
            .ShouldBe((LimitBreachSource.Recorded, FundLimitGroup.PieRequirement, null, "Shareholding", "Above 20%", null, id[2], "Alex Admin"));
        (recorded.Status, recorded.WithdrawnReason, recorded.WithdrawnByUserId, recorded.WithdrawnByName, recorded.WithdrawnAt)
            .ShouldBe((LimitBreachStatus.Withdrawn, "Wrong", id[2], "Alex", new DateTimeOffset(2028, 5, 20, 0, 0, 0, TimeSpan.Zero)));

        var row = await context.Set<FundTargetInvestmentMixRow>().IgnoreQueryFilters()
            .Select(item => new { Min = EF.Property<int?>(item, "Min"), Max = EF.Property<int?>(item, "Max") }).SingleAsync();
        (row.Min, row.Max).ShouldBe((90, 100));
        var settings = await context.Set<FundTaxSettings>().IgnoreQueryFilters()
            .Select(item => new
            {
                To = EF.Property<DateOnly?>(item, "MultiRatePieTo"),
                By = EF.Property<int?>(item, "LastDayStatedByUserId"),
                Name = EF.Property<string?>(item, "LastDayStatedByName"),
                At = EF.Property<DateTimeOffset?>(item, "LastDayStatedAt")
            }).SingleAsync();
        (settings.To, settings.By, settings.Name, settings.At)
            .ShouldBe((new DateOnly(2029, 3, 31), id[2], "Alex", new DateTimeOffset(2028, 4, 5, 0, 0, 0, TimeSpan.Zero)));
        (await context.Set<ManagedFund>().IgnoreQueryFilters().Select(item => EF.Property<DateOnly?>(item, "LimitsCheckedThrough")).SingleAsync())
            .ShouldBe(new DateOnly(2028, 5, 8));
        var run = await context.Set<ValuationRun>().IgnoreQueryFilters()
            .Select(item => new
            {
                Checks = EF.Property<int>(item, "FundLimitChecks"),
                Opened = EF.Property<int>(item, "FundLimitBreachesOpened"),
                Ended = EF.Property<int>(item, "FundLimitBreachesEnded")
            }).SingleAsync();
        (run.Checks, run.Opened, run.Ended).ShouldBe((3, 2, 1));
    }

    /// <summary>R26: the catalog row; granted to nobody by the script, and inserted once.</summary>
    [Test]
    public async Task TheCatalog_HasTheReport()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundLimitsCatalog");
        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        var row = (await db.ReadAsync("""
            SELECT [PublicId], [Name], [Function], [Scope], [AllowedTriggers], [IsActive], (SELECT COUNT(*) FROM [TenantReports]) FROM [Reports]
            WHERE [Code] = N'limit-breach-report';
            """)).Single();
        row.ShouldBe(
        [
            Guid.Parse("8b8fc6ad-83fc-4dd0-a8b5-09843d9045db"), "Limit Breach Report",
            "One managed fund of the firm for a quarter: the breaches of a limit of its investment policy, and what the firm said of each.",
            "Tenant", """["manual"]""", true, 0
        ]);
    }

    private static void TheScriptIsThere() => new FundLimitsSchemaTests().SchemaDirectory_Includes0114Script();

    /// <summary>A tenant with a fund (<c>@fund</c>) and a valuation run (<c>@run</c>).</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns] ([PublicId], [TenantId], [ThroughDate], [Trigger], [StartedAt], [AccountsProcessed], [AccountsFailed], [DaysValued],
            [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2028-05-08', 0, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();

        """;

    private static string Mix() => """

        INSERT INTO [FundTargetInvestmentMixes] ([PublicId], [TenantId], [ManagedFundId], [CreatedByUserId], [CreatedAt])
        VALUES (NEWID(), @a_tenant, @fund, @a_adviser, SYSDATETIMEOFFSET());
        DECLARE @mix int = SCOPE_IDENTITY();
        INSERT INTO [FundTargetInvestmentMixRows] ([TenantId], [FundTargetInvestmentMixId], [Category], [PercentValue]) VALUES (@a_tenant, @mix, 1, 100);

        """;

    private static string TaxSettings() => """

        INSERT INTO [FundTaxSettings] ([PublicId], [TenantId], [ManagedFundId], [MultiRatePieFrom], [StatedByUserId], [StatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-12-29', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    private static string Check(string name = "check") => $"""

        INSERT INTO [FundLimitChecks] ([TenantId], [ManagedFundId], [CheckDate], [UnitsOnIssue], [InvestorCount], [InvestorsAtFivePercent], [Complete],
            [ValuationRunId], [CreatedAt])
        VALUES (@a_tenant, @fund, '2028-05-08', 812400, 9, 4, 1, @run, SYSDATETIMEOFFSET());
        DECLARE @{name} bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line inside its range; <paramref name="limit"/> is the kind and the category.</summary>
    private static string Line(string limit = "0, 4") => $"""

        INSERT INTO [FundLimitCheckLines] ([TenantId], [FundLimitCheckId], [Kind], [Category], [Measured], [MinValue], [MaxValue], [Status])
        VALUES (@a_tenant, @check, {limit}, 50.19, 35, 50, 0);

        """;

    private static string Measured(string name = "breach") => $"""

        INSERT INTO [FundLimitBreaches] ([PublicId], [TenantId], [ManagedFundId], [Source], [LimitGroup], [Kind], [Category], [Status], [FirstDay], [LastDay],
            [MinValue], [MaxValue], [FirstMeasured], [LastMeasured], [PeakMeasured], [PeakDistance], [NetAssetValueOnFirstDay], [FoundAt])
        VALUES (NEWID(), @a_tenant, @fund, 0, 0, 0, 4, 0, '2028-05-08', '2028-05-11', 35, 50, 50.19, 50.53, 50.70, 0.70, 871159.75, SYSDATETIMEOFFSET());
        DECLARE @{name} int = SCOPE_IDENTITY();

        """;

    private static string Recorded(string name = "recorded") => $"""

        INSERT INTO [FundLimitBreaches] ([PublicId], [TenantId], [ManagedFundId], [Source], [LimitGroup], [Title], [Description], [Status], [FirstDay],
            [FoundAt], [RecordedByUserId], [RecordedByName])
        VALUES (NEWID(), @a_tenant, @fund, 1, 1, N'Shareholding', N'Above 20%', 0, '2028-05-02', SYSDATETIMEOFFSET(), @a_adviser, N'Alex Admin');
        DECLARE @{name} int = SCOPE_IDENTITY();

        """;

    private static string Assessment() => """

        INSERT INTO [FundLimitBreachAssessments] ([PublicId], [TenantId], [FundLimitBreachId], [Outcome], [AwareOn], [Cause], [Reason], [AssessedByUserId],
            [AssessedByName], [AssessedAt])
        VALUES (NEWID(), @a_tenant, @breach, 0, '2028-05-10', N'Rose', N'Above', @a_adviser, N'Alex Admin', SYSDATETIMEOFFSET());

        """;

    private static ApplicationDbContext OpenDb(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connectionString).Options);

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(547);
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
