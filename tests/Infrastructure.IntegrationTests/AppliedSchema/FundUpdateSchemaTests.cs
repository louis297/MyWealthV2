using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund-update §6: the settings of a fund update with the key personnel, the target investment mixes, the releases and the
/// catalog row (script 0113).</summary>
[Parallelizable]
public class FundUpdateSchemaTests
{
    private const string Script = "0113_fund_update.sql";

    [Test]
    public void SchemaDirectory_Includes0113Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>§6: every FK is RESTRICT, as every tenant key is (<see cref="TenantCompositeKeysSchemaTests"/>).</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [name] FROM sys.foreign_keys
            WHERE ([name] LIKE N'FK[_]FundUpdate%' OR [name] LIKE N'FK[_]FundKeyPersonnel%' OR [name] LIKE N'FK[_]FundTargetInvestment%')
                AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """);
        rows.Select(row => (string)row[0]).ShouldBe(
        [
            "FK_FundKeyPersonnel_FundUpdateSettings_TenantId_FundUpdateSettingsId",
            "FK_FundKeyPersonnel_Tenants_TenantId",
            "FK_FundTargetInvestmentMixes_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundTargetInvestmentMixes_Tenants_TenantId",
            "FK_FundTargetInvestmentMixes_Users_TenantId_CreatedByUserId",
            "FK_FundTargetInvestmentMixRows_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId",
            "FK_FundTargetInvestmentMixRows_Tenants_TenantId",
            "FK_FundUpdateReleases_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundUpdateReleases_ReportExecutions_TenantId_ReportExecutionId",
            "FK_FundUpdateReleases_Tenants_TenantId",
            "FK_FundUpdateReleases_Users_TenantId_ReleasedByUserId",
            "FK_FundUpdateReleases_Users_TenantId_WithdrawnByUserId",
            "FK_FundUpdateSettings_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundUpdateSettings_Tenants_TenantId",
            "FK_FundUpdateSettings_Users_TenantId_UpdatedByUserId"
        ], ignoreOrder: true);
    }

    [TestCase("[StatedRiskCategory] = 0, [StatedRiskBasis] = N'x'", "CK_FundUpdateSettings_StatedRiskCategory")]
    [TestCase("[StatedRiskCategory] = 8, [StatedRiskBasis] = N'x'", "CK_FundUpdateSettings_StatedRiskCategory")]
    [TestCase("[StatedRiskCategory] = 4", "CK_FundUpdateSettings_StatedRisk")]
    [TestCase("[StatedRiskBasis] = N'x'", "CK_FundUpdateSettings_StatedRisk")]
    public async Task SettingsOutsideTheChecks_Violate(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Settings()} UPDATE [FundUpdateSettings] SET {set} WHERE [Id] = @settings;", constraint);
    }

    [TestCase("[Position] = 0", "CK_FundKeyPersonnel_Position")]
    [TestCase("[Position] = 6", "CK_FundKeyPersonnel_Position")]
    [TestCase("[OtherTitle] = N'Manager'", "CK_FundKeyPersonnel_Other")]
    [TestCase("[OtherTitle] = N'Manager', [OtherOrganisation] = N'Sample', [OtherMonths] = 52", "CK_FundKeyPersonnel_Other")]
    [TestCase("[OtherTitle] = N'Manager', [OtherOrganisation] = N'Sample', [OtherMonths] = -1, [OtherIsCurrent] = 0", "CK_FundKeyPersonnel_OtherMonths")]
    [TestCase("[OtherTitle] = N'Manager', [OtherOrganisation] = N'Sample', [OtherMonths] = 1201, [OtherIsCurrent] = 0", "CK_FundKeyPersonnel_OtherMonths")]
    public async Task APersonOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Settings()}{Person()} UPDATE [FundKeyPersonnel] SET {set} WHERE [FundUpdateSettingsId] = @settings;", constraint);
    }

    [TestCase("[Category] = 0", "CK_FundTargetInvestmentMixRows_Category")]
    [TestCase("[Category] = 10", "CK_FundTargetInvestmentMixRows_Category")]
    [TestCase("[PercentValue] = 0", "CK_FundTargetInvestmentMixRows_PercentValue")]
    [TestCase("[PercentValue] = 101", "CK_FundTargetInvestmentMixRows_PercentValue")]
    public async Task ARowOfAMixOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Mix()} UPDATE [FundTargetInvestmentMixRows] SET {set} WHERE [FundTargetInvestmentMixId] = @mix;", constraint);
    }

    [TestCase("[QuarterEnd] = '2028-03-30'", "CK_FundUpdateReleases_QuarterEnd")]
    [TestCase("[QuarterEnd] = '2028-04-30'", "CK_FundUpdateReleases_QuarterEnd")]
    [TestCase("[QuarterEnd] = '2028-05-31'", "CK_FundUpdateReleases_QuarterEnd")]
    [TestCase("[WithdrawnReason] = N'x'", "CK_FundUpdateReleases_Withdrawn")]
    [TestCase("[WithdrawnAt] = SYSDATETIMEOFFSET()", "CK_FundUpdateReleases_Withdrawn")]
    [TestCase("[ReplacedAt] = SYSDATETIMEOFFSET(), [WithdrawnReason] = N'x', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'A', [WithdrawnAt] = SYSDATETIMEOFFSET()", "CK_FundUpdateReleases_OneEnd")]
    public async Task AReleaseOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Release()} UPDATE [FundUpdateReleases] SET {set} WHERE [Id] = @release;", constraint);
    }

    /// <summary>R3: the four quarter ends.</summary>
    [TestCase("2028-03-31")]
    [TestCase("2028-06-30")]
    [TestCase("2028-09-30")]
    [TestCase("2028-12-31")]
    public async Task AQuarterEnd_IsTaken(string day)
    {
        TheScriptIsThere();
        (await RunAsync($"{World()}{Release()} UPDATE [FundUpdateReleases] SET [QuarterEnd] = '{day}' WHERE [Id] = @release; SELECT @@ROWCOUNT;"))
            .ShouldBe(1);
    }

    /// <summary>R4, R6, R7: one record per fund, one person per place, one first row, one row per day and one per category.</summary>
    [TestCase("settings", "UQ_FundUpdateSettings_ManagedFundId")]
    [TestCase("person", "UQ_FundKeyPersonnel_FundUpdateSettingsId_Position")]
    [TestCase("first", "UX_FundTargetInvestmentMixes_ManagedFundId_First")]
    [TestCase("day", "UX_FundTargetInvestmentMixes_ManagedFundId_EffectiveFrom")]
    [TestCase("category", "UQ_FundTargetInvestmentMixRows_FundTargetInvestmentMixId_Category")]
    [TestCase("release", "UX_FundUpdateReleases_ManagedFundId_QuarterEnd_Current")]
    public async Task ASecondOne_Violates(string what, string constraint)
    {
        TheScriptIsThere();
        var statement = what switch
        {
            "settings" => Settings() + Settings("second"),
            "person" => Settings() + Person() + Person(),
            "first" => Mix() + Mix("second"),
            "day" => Mix(from: "'2028-07-01'") + Mix("second", "'2028-07-01'"),
            "category" => Mix() + "INSERT INTO [FundTargetInvestmentMixRows] ([TenantId], [FundTargetInvestmentMixId], [Category], [PercentValue]) VALUES (@a_tenant, @mix, 1, 5);",
            _ => Release() + Release("second")
        };
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(World() + statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBeOneOf(2601, 2627);
    }

    /// <summary>R40, R41: a release that was replaced or withdrawn leaves the quarter free for the next one.</summary>
    [TestCase("[ReplacedAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[WithdrawnReason] = N'x', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'A', [WithdrawnAt] = SYSDATETIMEOFFSET()")]
    public async Task AnEndedRelease_LeavesTheQuarterFree(string end)
    {
        TheScriptIsThere();
        (await RunAsync($"""
            {World()}{Release()}
            UPDATE [FundUpdateReleases] SET {end} WHERE [Id] = @release;
            {Release("second")}
            SELECT COUNT(*) FROM [FundUpdateReleases] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(2);
    }

    /// <summary>§6: what EF reads and writes of each column, and the rows that go with their parent.</summary>
    [Test]
    public async Task TheMapping_ReadsAndWritesEachColumn()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundUpdateEf");
        await db.ApplyAllAsync();
        var id = (await db.ReadAsync($"""
            {World()}{Settings()}{Person()}{Mix(from: "'2028-07-01'")}{Release()}
            UPDATE [FundUpdateSettings] SET [SchemeName] = N'Scheme', [Description] = N'About', [RiskProfileUrl] = N'https://a.test',
                [OfferRegisterUrl] = N'https://b.test', [CurrencyHedging] = N'None', [Notes] = N'Note', [StatedRiskCategory] = 5,
                [StatedRiskBasis] = N'Index', [PreparedUnderActStated] = 1;
            UPDATE [FundKeyPersonnel] SET [OtherTitle] = N'Manager', [OtherOrganisation] = N'Sample', [OtherMonths] = 52, [OtherIsCurrent] = 0;
            UPDATE [FundUpdateReleases] SET [WithdrawnReason] = N'Wrong', [WithdrawnByUserId] = @a_adviser, [WithdrawnByName] = N'Alex',
                [WithdrawnAt] = '2028-04-05T00:00:00Z';
            SELECT @a_tenant, @fund, @a_adviser, @execution;
            """)).Single().Select(Convert.ToInt32).ToArray();

        await using (var context = OpenDb(db.ConnectionString))
        {
            var settings = await context.Set<FundUpdateSettings>().IgnoreQueryFilters().Include(row => row.KeyPersonnel).SingleAsync();
            (settings.TenantId, settings.ManagedFundId, settings.SchemeName, settings.Description, settings.RiskProfileUrl, settings.OfferRegisterUrl)
                .ShouldBe((id[0], id[1], "Scheme", "About", "https://a.test", "https://b.test"));
            (settings.CurrencyHedging, settings.Notes, settings.StatedRiskCategory, settings.StatedRiskBasis, settings.PreparedUnderActStated)
                .ShouldBe(("None", "Note", 5, "Index", true));
            (settings.UpdatedByUserId, settings.UpdatedByName).ShouldBe((id[2], "Alex Admin"));
            settings.RowVersion.Length.ShouldBe(8);
            var person = settings.KeyPersonnel.Single();
            (person.TenantId, person.Position, person.Name, person.Title, person.PositionSince)
                .ShouldBe((id[0], 1, "Rua Example", "Chief investment officer", new DateOnly(2026, 10, 1)));
            (person.OtherTitle, person.OtherOrganisation, person.OtherMonths, person.OtherIsCurrent).ShouldBe(("Manager", "Sample", 52, false));

            var mix = await context.Set<FundTargetInvestmentMix>().IgnoreQueryFilters().Include(row => row.Rows).SingleAsync();
            (mix.TenantId, mix.ManagedFundId, mix.EffectiveFrom, mix.CreatedByUserId).ShouldBe((id[0], id[1], new DateOnly(2028, 7, 1), id[2]));
            mix.RowVersion.Length.ShouldBe(8);
            mix.Rows.Select(row => (row.TenantId, row.Category, row.Percent)).ShouldBe([(id[0], AssetCategory.CashAndCashEquivalents, 100)]);

            var release = await context.Set<FundUpdateRelease>().IgnoreQueryFilters().SingleAsync();
            (release.TenantId, release.ManagedFundId, release.QuarterEnd, release.ReportExecutionId, release.ReleasedByUserId, release.ReleasedByName)
                .ShouldBe((id[0], id[1], new DateOnly(2028, 3, 31), id[3], id[2], "Alex Admin"));
            (release.WithdrawnReason, release.WithdrawnByUserId, release.WithdrawnByName, release.WithdrawnAt)
                .ShouldBe(("Wrong", id[2], "Alex", new DateTimeOffset(2028, 4, 5, 0, 0, 0, TimeSpan.Zero)));

            context.Entry(settings).Property(row => row.StatedRiskCategory).CurrentValue = 6;
            context.Entry(mix.Rows.Single()).Property(row => row.Category).CurrentValue = AssetCategory.Other;
            context.Entry(mix.Rows.Single()).Property(row => row.Percent).CurrentValue = 99;
            await context.SaveChangesAsync();
        }

        (await db.ReadAsync("SELECT (SELECT [StatedRiskCategory] FROM [FundUpdateSettings]), [Category], [PercentValue] FROM [FundTargetInvestmentMixRows];"))
            .Single().ShouldBe([(byte)6, (byte)9, (byte)99]);
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Remove(await context.Set<FundUpdateSettings>().IgnoreQueryFilters().Include(row => row.KeyPersonnel).SingleAsync());
            context.Remove(await context.Set<FundTargetInvestmentMix>().IgnoreQueryFilters().Include(row => row.Rows).SingleAsync());
            await context.SaveChangesAsync();
        }

        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [FundKeyPersonnel]), (SELECT COUNT(*) FROM [FundTargetInvestmentMixRows]);"))
            .Single().ShouldBe([0, 0]);
    }

    /// <summary>R31: the catalog row; granted to nobody by the script, and inserted once.</summary>
    [Test]
    public async Task TheCatalog_HasTheReport()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundUpdateCatalog");
        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        var row = (await db.ReadAsync("""
            SELECT [PublicId], [Name], [Function], [Scope], [AllowedTriggers], [IsActive], (SELECT COUNT(*) FROM [TenantReports]) FROM [Reports]
            WHERE [Code] = N'fund-update';
            """)).Single();
        row.ShouldBe(
        [
            Guid.Parse("88c655a2-9dd1-4655-9a86-0b0bd8e8470c"), "Fund Update",
            "One managed fund of the firm at the end of a quarter: its value, its returns before and after tax, its fund charges, what it invests in and its risk indicator.",
            "Tenant", """["manual"]""", true, 0
        ]);
    }

    private static void TheScriptIsThere() => new FundUpdateSchemaTests().SchemaDirectory_Includes0113Script();

    /// <summary>A tenant with a fund (<c>@fund</c>) and an execution of the report (<c>@execution</c>).</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
        SELECT NEWID(), [Id], @a_tenant, N'Manual', N'Queued', N'[]', SYSDATETIMEOFFSET(), N'test' FROM [Reports] WHERE [Code] = N'fund-update';
        DECLARE @execution int = SCOPE_IDENTITY();

        """;

    private static string Settings(string name = "settings") => $"""

        INSERT INTO [FundUpdateSettings] ([TenantId], [ManagedFundId], [PreparedUnderActStated], [UpdatedByUserId], [UpdatedByName], [UpdatedAt])
        VALUES (@a_tenant, @fund, 0, @a_adviser, N'Alex Admin', SYSDATETIMEOFFSET());
        DECLARE @{name} int = SCOPE_IDENTITY();

        """;

    private static string Person() => """

        INSERT INTO [FundKeyPersonnel] ([TenantId], [FundUpdateSettingsId], [Position], [Name], [Title], [PositionSince])
        VALUES (@a_tenant, @settings, 1, N'Rua Example', N'Chief investment officer', '2026-10-01');

        """;

    private static string Mix(string name = "mix", string from = "NULL") => $"""

        INSERT INTO [FundTargetInvestmentMixes] ([PublicId], [TenantId], [ManagedFundId], [EffectiveFrom], [CreatedByUserId], [CreatedAt])
        VALUES (NEWID(), @a_tenant, @fund, {from}, @a_adviser, SYSDATETIMEOFFSET());
        DECLARE @{name} int = SCOPE_IDENTITY();
        INSERT INTO [FundTargetInvestmentMixRows] ([TenantId], [FundTargetInvestmentMixId], [Category], [PercentValue]) VALUES (@a_tenant, @{name}, 1, 100);

        """;

    private static string Release(string name = "release") => $"""

        INSERT INTO [FundUpdateReleases]
            ([PublicId], [TenantId], [ManagedFundId], [QuarterEnd], [ReportExecutionId], [ReleasedByUserId], [ReleasedByName], [ReleasedAt])
        VALUES (NEWID(), @a_tenant, @fund, '2028-03-31', @execution, @a_adviser, N'Alex Admin', SYSDATETIMEOFFSET());
        DECLARE @{name} int = SCOPE_IDENTITY();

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
