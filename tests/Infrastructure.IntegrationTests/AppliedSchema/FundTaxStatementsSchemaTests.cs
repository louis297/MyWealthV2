using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund-tax-statements §6: the IRD number of a Customer and of a fund, the record of an Inland Revenue file, and the three
/// catalog rows (script 0112).</summary>
[Parallelizable]
public class FundTaxStatementsSchemaTests
{
    private const string Script = "0112_fund_tax_statements.sql";

    private const string Hash = "0x9F2C000000000000000000000000000000000000000000000000000000000001";

    private static readonly byte[] HashBytes = Convert.FromHexString(Hash[2..]);

    [Test]
    public void SchemaDirectory_Includes0112Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>§6: every FK is RESTRICT.</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        (await RunAsync("""
            SELECT STRING_AGG(CONVERT(nvarchar(max), [name]), N',') WITHIN GROUP (ORDER BY [name]) FROM sys.foreign_keys
            WHERE ([name] LIKE N'FK[_]InlandRevenueFiles%' OR [name] LIKE N'FK[_]CustomerTaxProfiles%IrdNumber%')
                AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_CustomerTaxProfiles_Users_TenantId_IrdNumberStoredByUserId",
            "FK_InlandRevenueFiles_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_InlandRevenueFiles_ManagedFunds_TenantId_ManagedFundId",
            "FK_InlandRevenueFiles_Tenants_TenantId",
            "FK_InlandRevenueFiles_Users_TenantId_MadeByUserId"
        }));
    }

    /// <summary>R4: nine digits, only while the number is held, with who stored it and when.</summary>
    [Test]
    public async Task AProfile_MayHoldANumberOfNineDigits()
    {
        TheScriptIsThere();
        (await RunAsync($"{World()}{Profile()}{StoreNumber()} SELECT [IrdNumber] FROM [CustomerTaxProfiles] WHERE [UserId] = @a_customer;"))
            .ShouldBe("035901981");
    }

    [TestCase("[IrdNumber] = '35901981'", "CK_CustomerTaxProfiles_IrdNumber")]
    [TestCase("[IrdNumber] = '03590198A'", "CK_CustomerTaxProfiles_IrdNumber")]
    [TestCase("[IrdNumberHeld] = 0", "CK_CustomerTaxProfiles_IrdNumberNeedsHeld")]
    [TestCase("[IrdNumberStoredByUserId] = NULL", "CK_CustomerTaxProfiles_IrdNumberStored")]
    [TestCase("[IrdNumberStoredAt] = NULL", "CK_CustomerTaxProfiles_IrdNumberStored")]
    [TestCase("[IrdNumber] = NULL", "CK_CustomerTaxProfiles_IrdNumberStored")]
    public async Task ANumberOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{Profile()}{StoreNumber()} UPDATE [CustomerTaxProfiles] SET {set} WHERE [UserId] = @a_customer;", constraint);
    }

    /// <summary>R7.</summary>
    [Test]
    public async Task TheSettingsOfAFund_MayHoldANumberOfNineDigits()
    {
        TheScriptIsThere();
        (await RunAsync($"{World()} UPDATE [FundTaxSettings] SET [IrdNumber] = '049091850' WHERE [ManagedFundId] = @fund; SELECT @@ROWCOUNT;")).ShouldBe(1);
        await ShouldViolate(
            $"{World()} UPDATE [FundTaxSettings] SET [IrdNumber] = '49091850' WHERE [ManagedFundId] = @fund;", "CK_FundTaxSettings_IrdNumber");
    }

    /// <summary>R39: a file of a quarter names it, and a file of a year does not.</summary>
    [TestCase("[Kind] = 3", "CK_InlandRevenueFiles_Kind")]
    [TestCase("[Kind] = 1", "CK_InlandRevenueFiles_Quarter")]
    [TestCase("[FundTaxQuarterId] = NULL", "CK_InlandRevenueFiles_Quarter")]
    [TestCase("[Lines] = 0", "CK_InlandRevenueFiles_Lines")]
    [TestCase("[InvestorNumbersMissing] = -1", "CK_InlandRevenueFiles_InvestorNumbersMissing")]
    [TestCase("[InvestorNumbersMissing] = 2", "CK_InlandRevenueFiles_InvestorNumbersMissing")]
    public async Task ARecordOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolate($"{World()}{File()} UPDATE [InlandRevenueFiles] SET {set} WHERE [Id] = @file;", constraint);
    }

    /// <summary>§6: what EF reads and writes of the columns and of the table.</summary>
    [Test]
    public async Task TheMapping_ReadsAndWritesEachColumn()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundTaxStatementsEf");
        await db.ApplyAllAsync();
        var id = (await db.ReadAsync($"""
            {World()}{Profile()}{StoreNumber()}{File()}
            UPDATE [FundTaxSettings] SET [IrdNumber] = '049091850' WHERE [ManagedFundId] = @fund;
            SELECT @a_tenant, @fund, @quarter, @a_customer, @a_adviser, @file;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var at = new DateTimeOffset(2028, 5, 10, 1, 15, 0, TimeSpan.Zero);

        await using (var context = OpenDb(db.ConnectionString))
        {
            var profile = await context.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
                .Select(item => new
                {
                    Number = EF.Property<IrdNumber?>(item, "IrdNumber"),
                    By = EF.Property<int?>(item, "IrdNumberStoredByUserId"),
                    At = EF.Property<DateTimeOffset?>(item, "IrdNumberStoredAt")
                })
                .SingleAsync();
            (profile.Number, profile.By, profile.At.HasValue).ShouldBe((IrdNumber.TryParse("35901981"), id[4], true));
            (await context.FundTaxSettings.IgnoreQueryFilters().AsNoTracking().Select(item => EF.Property<IrdNumber?>(item, "IrdNumber")).SingleAsync())
                .ShouldBe(IrdNumber.TryParse("49091850"));

            var stored = await context.Set<InlandRevenueFile>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
            (stored.Id, stored.TenantId, stored.ManagedFundId, stored.Kind, stored.TaxYear, stored.FundTaxQuarterId)
                .ShouldBe((id[5], id[0], id[1], InlandRevenueFileKind.PeriodicReturn, 2028, id[2]));
            (stored.PeriodEnd, stored.Lines, stored.InvestorNumbersMissing, stored.MadeByUserId, stored.MadeByName)
                .ShouldBe((new DateOnly(2027, 12, 31), 1, 0, id[4], "Alex Admin"));
            stored.Sha256.ShouldBe(HashBytes);

            context.Set<InlandRevenueFile>().Add(InlandRevenueFile.Record(
                id[0], id[1], InlandRevenueFileKind.InvestorCertificates, 2028, null, new DateOnly(2028, 3, 31), 5, 2, HashBytes, id[4], "Alex Admin", at));
            await context.SaveChangesAsync();
        }

        (await db.ReadAsync("""
            SELECT [Kind], [TaxYear], [FundTaxQuarterId], [PeriodEnd], [Lines], [InvestorNumbersMissing], [Sha256], [MadeAt]
            FROM [InlandRevenueFiles] WHERE [Kind] = 2;
            """)).Single().ShouldBe([2, 2028, DBNull.Value, new DateTime(2028, 3, 31), 5, 2, HashBytes, at]);
    }

    /// <summary>R15, R23, R40: the three reports; granted to nobody by the script.</summary>
    [Test]
    public async Task TheCatalog_HasTheThreeReports()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [Code], [PublicId], [Name], [Function], [Scope], [AllowedTriggers], [IsActive] FROM [Reports]
            WHERE [Code] IN (N'customer-fund-exit-notice', N'customer-fund-tax-statement', N'fund-tax-return-report') ORDER BY [Code]
            """);

        rows.Select(row => ((string)row[0], (Guid)row[1], (string)row[2], (string)row[3], (string)row[4], (string)row[5], (bool)row[6])).ShouldBe(
        [
            ("customer-fund-exit-notice", Guid.Parse("31083fa9-e73d-4366-bdb1-1bf4709e8575"), "Fund Exit Notice",
                "A notice to a Customer who left a managed fund of the firm of the income of the quarter that the fund did not tax.",
                "Customer", """["event"]""", true),
            ("customer-fund-tax-statement", Guid.Parse("431c6a98-275f-4e9a-960e-dafd251fc316"), "Fund Tax Statement",
                "The income that the firm's managed funds attributed to one Customer in one tax year, with the rate, the tax paid for them and the credits.",
                "Customer", """["manual"]""", true),
            ("fund-tax-return-report", Guid.Parse("51870a5a-dcb7-4361-aa6b-96f56bca8c9b"), "Fund Tax Return Report",
                "The tax of one managed fund of the firm for one tax year: the figures of each quarter and of the year, as the firm returns them to Inland Revenue.",
                "Tenant", """["manual"]""", true)
        ]);
    }

    /// <summary>§6: rows that the script meets have no number, and the script is applied once.</summary>
    [Test]
    public async Task RowsTheScriptMet_HaveNoNumber()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundTaxStatements");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"{World()}{Profile()}");

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("""
            SELECT (SELECT COUNT(*) FROM [CustomerTaxProfiles] WHERE [IrdNumberHeld] = 1 AND [IrdNumber] IS NULL AND [IrdNumberStoredAt] IS NULL),
                (SELECT COUNT(*) FROM [FundTaxSettings] WHERE [IrdNumber] IS NULL), (SELECT COUNT(*) FROM [InlandRevenueFiles]),
                (SELECT COUNT(*) FROM [Reports] WHERE [Code] LIKE N'%fund-tax%' OR [Code] LIKE N'%fund-exit%'), (SELECT COUNT(*) FROM [TenantReports]);
            """)).Single().ShouldBe([1, 1, 0, 3, 0]);
    }

    private static void TheScriptIsThere() => new FundTaxStatementsSchemaTests().SchemaDirectory_Includes0112Script();

    /// <summary>A tenant with a fund (<c>@fund</c>), its tax settings and an open tax quarter (<c>@quarter</c>), as the schema was before
    /// the script too.</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [FundTaxSettings] ([PublicId], [TenantId], [ManagedFundId], [MultiRatePieFrom], [StatedByUserId], [StatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-12-29', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-12-31', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundTaxQuarters]
            ([PublicId], [TenantId], [ManagedFundId], [TaxYear], [Quarter], [FromDate], [ToDate], [Status], [Complete], [AttributedAmount],
             [PaymentStatus], [WorkedOutRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 2028, 3, '2027-12-29', '2027-12-31', 1, 1, 4500, 0, @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @quarter int = SCOPE_IDENTITY();

        """;

    private static string Profile() => """

        INSERT INTO [CustomerTaxProfiles]
            ([UserId], [TenantId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_customer, @a_tenant, 0, 1, NULL, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    private static string StoreNumber() => """

        UPDATE [CustomerTaxProfiles]
        SET [IrdNumber] = '035901981', [IrdNumberStoredByUserId] = @a_adviser, [IrdNumberStoredAt] = SYSDATETIMEOFFSET()
        WHERE [UserId] = @a_customer;

        """;

    /// <summary>The record of a periodic return in <c>@file</c>.</summary>
    private static string File() => $"""

        INSERT INTO [InlandRevenueFiles]
            ([PublicId], [TenantId], [ManagedFundId], [Kind], [TaxYear], [FundTaxQuarterId], [PeriodEnd], [Lines], [InvestorNumbersMissing],
             [Sha256], [MadeByUserId], [MadeByName], [MadeAt])
        VALUES (NEWID(), @a_tenant, @fund, 0, 2028, @quarter, '2027-12-31', 1, 0, {Hash}, @a_adviser, N'Alex Admin', SYSDATETIMEOFFSET());
        DECLARE @file int = SCOPE_IDENTITY();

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
