using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Infrastructure.Data;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Portfolio-purpose §6: <c>InstrumentAssetCategories</c>, <c>PortfolioSuitedProfiles</c> and the four columns
/// (script 0096), and who stated the purpose of a portfolio (script 0103).</summary>
[Parallelizable]
public class PortfolioPurposeSchemaTests
{
    private const string Script = "0096_portfolio_purpose.sql";

    private const string StatedByScript = "0103_portfolio_purpose_stated_by.sql";

    [Test]
    public async Task TheFourColumns_AreNullable()
    {
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.columns
            WHERE [is_nullable] = 1
              AND (([object_id] = OBJECT_ID(N'Instruments') AND [name] = N'AssetCategoryNote')
                   OR ([object_id] = OBJECT_ID(N'Portfolios') AND [name] IN (N'Description', N'Objective', N'PurposeStatedAt')));
            """)).ShouldBe(4);
    }

    // R20: nobody, a SystemAdmin with no id, and a person of the firm.
    [TestCase("NULL", "NULL", "NULL")]
    [TestCase("SYSDATETIMEOFFSET()", "NULL", "NULL")]
    [TestCase("SYSDATETIMEOFFSET()", "NULL", "N'Sam System'")]
    [TestCase("SYSDATETIMEOFFSET()", "@a_adviser", "N'Adviser'")]
    public async Task APersonInsideTheCheck_IsStored(string at, string userId, string name)
    {
        (await StoredByAsync(at, userId, name)).ShouldBe(1);
    }

    [TestCase("SYSDATETIMEOFFSET()", "@a_adviser", "NULL")]
    [TestCase("NULL", "NULL", "N'Sam System'")]
    public async Task APersonWithNoName_OrWithNoTime_ViolatesTheCheck(string at, string userId, string name)
    {
        await RequireStatedByAsync();
        await ShouldViolateAsync(547, "CK_Portfolios_PurposeStatedBy", World() + StatedBy(at, userId, name));
    }

    [Test]
    public async Task Apply_LeavesAPurposeThatWasStatedBefore_WithNoPerson()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PortfolioPurposeStatedByBackfill");
        await db.ApplyBeforeAsync(StatedByScript);
        await db.ExecuteAsync(World() + "UPDATE [Portfolios] SET [Objective] = N'Growth.', [PurposeStatedAt] = SYSDATETIMEOFFSET();");

        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT COL_LENGTH(N'Portfolios', N'PurposeStatedByName')")).Single()[0].ShouldBe((short)400);
        (await db.ReadAsync("SELECT [Objective], [PurposeStatedByUserId], [PurposeStatedByName] FROM [Portfolios]")).Single()
            .ShouldBe(["Growth.", DBNull.Value, DBNull.Value]);
    }

    [TestCase(1, 1)]
    [TestCase(9, 100)]
    public async Task ACategoryRowInsideTheChecks_Inserts(int category, int percent)
    {
        (await RunAsync($"""
            {World()}
            {Category("@a_tenant", "@a_instrument", category, percent)}
            SELECT COUNT(*) FROM [InstrumentAssetCategories] WHERE [InstrumentId] = @a_instrument;
            """)).ShouldBe(1);
    }

    [TestCase(0, 100, "CK_InstrumentAssetCategories_Category")]
    [TestCase(10, 100, "CK_InstrumentAssetCategories_Category")]
    [TestCase(5, 0, "CK_InstrumentAssetCategories_Percent")]
    [TestCase(5, 101, "CK_InstrumentAssetCategories_Percent")]
    public async Task ACategoryRowOutsideTheChecks_Violates(int category, int percent, string constraint)
    {
        await ShouldViolateAsync(547, constraint, $"""
            {World()}
            {Category("@a_tenant", "@a_instrument", category, percent)}
            """);
    }

    [Test]
    public async Task ASecondRowForOneCategory_ViolatesTheKey()
    {
        await ShouldViolateAsync(2627, "UQ_InstrumentAssetCategories_InstrumentId_Category", $"""
            {World()}
            {Category("@a_tenant", "@a_instrument", 5, 60)}
            {Category("@a_tenant", "@a_instrument", 5, 40)}
            """);
    }

    [Test]
    public async Task ASecondRowForOneName_ViolatesTheKey_WithoutRegardToCase()
    {
        await ShouldViolateAsync(2627, "UQ_PortfolioSuitedProfiles_PortfolioId_Name", $"""
            {World()}
            {Profile("@a_tenant", "@a_portfolio", "Balanced")}
            {Profile("@a_tenant", "@a_portfolio", "balanced")}
            """);
    }

    [Test]
    public async Task ARowWhoseTenantIsNotItsParents_ViolatesTheCompositeKey()
    {
        var twoTenants = World() + World("b");
        await ShouldViolateAsync(547, "FK_InstrumentAssetCategories_Instruments_TenantId_InstrumentId",
            twoTenants + Category("@a_tenant", "@b_instrument", 5, 100));
        await ShouldViolateAsync(547, "FK_PortfolioSuitedProfiles_Portfolios_TenantId_PortfolioId",
            twoTenants + Profile("@a_tenant", "@b_portfolio", "Balanced"));
    }

    [Test]
    public async Task Apply_LeavesExistingInstrumentsAndPortfoliosWithNothingStated()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PortfolioPurposeBackfill");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(World());

        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT OBJECT_ID(N'InstrumentAssetCategories')")).Single()[0].ShouldNotBe(DBNull.Value);
        var rows = await db.ReadAsync("""
            SELECT (SELECT COUNT(*) FROM [Instruments]),
                   (SELECT COUNT(*) FROM [Instruments] WHERE [AssetCategoryNote] IS NOT NULL),
                   (SELECT COUNT(*) FROM [InstrumentAssetCategories]),
                   (SELECT COUNT(*) FROM [Portfolios]),
                   (SELECT COUNT(*) FROM [Portfolios]
                    WHERE [Description] IS NOT NULL OR [Objective] IS NOT NULL OR [PurposeStatedAt] IS NOT NULL),
                   (SELECT COUNT(*) FROM [PortfolioSuitedProfiles]);
            """);
        var counts = rows.Single().Select(Convert.ToInt32).ToArray();
        counts[0].ShouldBeGreaterThan(0);
        counts[3].ShouldBe(1);
        new[] { counts[1], counts[2], counts[4], counts[5] }.ShouldAllBe(count => count == 0);
    }

    [Test]
    public async Task EfRoundTrip_KeepsTheStatementsThroughAChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PortfolioPurposeEf");
        await db.ApplyAllAsync();
        (await db.ReadAsync("SELECT OBJECT_ID(N'InstrumentAssetCategories')")).Single()[0].ShouldNotBe(DBNull.Value);
        var ids = (await db.ReadAsync($"""
            {World()}
            SELECT @a_tenant, @a_adviser;
            """)).Single();
        var (tenantId, adviserId) = (Convert.ToInt32(ids[0]), Convert.ToInt32(ids[1]));
        var at = new DateTimeOffset(2026, 12, 23, 2, 10, 0, TimeSpan.Zero);
        var nzd = Currency.Create("NZD", "New Zealand Dollar", 2);

        var instrument = Instrument.Create(tenantId, "BAL", "Balanced Fund", nzd);
        instrument.SetAssetCategories(
            [new AssetCategoryInput(AssetCategory.InternationalEquities, 60), new AssetCategoryInput(AssetCategory.NewZealandFixedInterest, 40)],
            "From the fund's target mix.");
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Instruments.Add(instrument);
            Stamp(context);
            await context.SaveChangesAsync();
        }

        var portfolio = Portfolio.Create(
            tenantId, "Balanced model", nzd, [(instrument.Id, 100m)],
            purpose: new PortfolioPurpose(
                "Shares and bonds.", "Moderate growth.", ["Balanced", "Growth"], at, new PurposeAuthor(adviserId, "Adviser")));
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Portfolios.Add(portfolio);
            Stamp(context);
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var storedInstrument = await context.Instruments.Include(row => row.AssetCategories)
                .SingleAsync(row => row.PublicId == instrument.PublicId);
            storedInstrument.AssetCategoryNote.ShouldBe("From the fund's target mix.");
            Rows(storedInstrument).ShouldBe(
                [(tenantId, AssetCategory.NewZealandFixedInterest, 40), (tenantId, AssetCategory.InternationalEquities, 60)]);
            storedInstrument.SetAssetCategories(
                [new AssetCategoryInput(AssetCategory.InternationalEquities, 70), new AssetCategoryInput(AssetCategory.Commodities, 30)], null);

            var stored = await context.Portfolios.Include(row => row.SuitedProfiles).SingleAsync(row => row.PublicId == portfolio.PublicId);
            stored.Description.ShouldBe("Shares and bonds.");
            stored.Objective.ShouldBe("Moderate growth.");
            stored.PurposeStatedAt.ShouldBe(at);
            (stored.PurposeStatedByUserId, stored.PurposeStatedByName).ShouldBe((adviserId, "Adviser"));
            Names(stored).ShouldBe([(tenantId, "Balanced"), (tenantId, "Growth")]);
            stored.StatePurpose(null, null, ["GROWTH", "Aggressive"], at.AddDays(1), new PurposeAuthor(null, "Sam System"));
            Stamp(context);
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var storedInstrument = await context.Instruments.AsNoTracking().Include(row => row.AssetCategories)
                .SingleAsync(row => row.PublicId == instrument.PublicId);
            storedInstrument.AssetCategoryNote.ShouldBeNull();
            Rows(storedInstrument).ShouldBe(
                [(tenantId, AssetCategory.InternationalEquities, 70), (tenantId, AssetCategory.Commodities, 30)]);
            var stored = await context.Portfolios.AsNoTracking().Include(row => row.SuitedProfiles)
                .SingleAsync(row => row.PublicId == portfolio.PublicId);
            stored.Description.ShouldBeNull();
            stored.PurposeStatedAt.ShouldBe(at.AddDays(1));
            (stored.PurposeStatedByUserId, stored.PurposeStatedByName).ShouldBe((null, "Sam System"));
            Names(stored).ShouldBe([(tenantId, "Aggressive"), (tenantId, "GROWTH")]);
        }
    }

    private static IEnumerable<(int, AssetCategory, int)> Rows(Instrument instrument) =>
        instrument.AssetCategories.OrderBy(row => row.Category).Select(row => (row.TenantId, row.Category, row.Percent));

    private static IEnumerable<(int, string)> Names(Portfolio portfolio) =>
        portfolio.SuitedProfiles.OrderBy(row => row.Name, StringComparer.Ordinal).Select(row => (row.TenantId, row.Name));

    /// <summary>These contexts have no audit interceptor.</summary>
    private static void Stamp(ApplicationDbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<Domain.Common.BaseAuditableEntity>())
        {
            entry.Entity.CreatedBy ??= "test";
        }
    }

    /// <summary>A tenant with its instrument and its portfolio, in <c>@a_tenant</c>, <c>@a_instrument</c> and
    /// <c>@a_portfolio</c>.</summary>
    private static string World(string prefix = "a") =>
        ScratchSchemaDatabase.TenantRows(prefix, Guid.NewGuid().ToString("N")[..12]) + Environment.NewLine;

    private static string StatedBy(string at, string userId, string name) => $"""
        UPDATE [Portfolios] SET [PurposeStatedAt] = {at}, [PurposeStatedByUserId] = {userId}, [PurposeStatedByName] = {name}
        WHERE [Id] = @a_portfolio;
        """;

    private static async Task<object?> StoredByAsync(string at, string userId, string name)
    {
        await RequireStatedByAsync();
        return await RunAsync(World() + StatedBy(at, userId, name) + "SELECT @@ROWCOUNT;");
    }

    private static async Task RequireStatedByAsync() =>
        (await RunAsync("SELECT COL_LENGTH(N'Portfolios', N'PurposeStatedByName')")).ShouldBe((short)400);

    private static string Category(string tenant, string instrument, int category, int percent) => $"""
        INSERT INTO [InstrumentAssetCategories] ([TenantId], [InstrumentId], [Category], [Percent], [Created], [CreatedBy])
        VALUES ({tenant}, {instrument}, {category}, {percent}, SYSDATETIMEOFFSET(), N'test');
        """;

    private static string Profile(string tenant, string portfolio, string name) => $"""
        INSERT INTO [PortfolioSuitedProfiles] ([TenantId], [PortfolioId], [Name], [Created], [CreatedBy])
        VALUES ({tenant}, {portfolio}, N'{name}', SYSDATETIMEOFFSET(), N'test');
        """;

    private static async Task ShouldViolateAsync(int number, string constraint, string statement)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));
        exception.Number.ShouldBe(number, exception.Message);
        exception.Message.ShouldContain(constraint);
    }

    private static ApplicationDbContext OpenDb(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connectionString).Options);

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
