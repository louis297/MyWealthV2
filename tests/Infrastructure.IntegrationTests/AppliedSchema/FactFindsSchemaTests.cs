using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fact-finds §6: the five tables of a fact find (script 0094).</summary>
[Parallelizable]
public class FactFindsSchemaTests
{
    private const string Script = "0094_fact_finds.sql";

    private static readonly DateOnly Day = new(2026, 12, 23);

    [Test]
    public void SchemaDirectory_Includes0094Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheFiveTables_AreThere_AndTheKeyToAGoalHasAnIndex()
    {
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.tables
            WHERE [name] IN (N'FactFinds', N'FactFindVersions', N'FactFindLines', N'FactFindGoals', N'FactFindVersionGoals');
            """)).ShouldBe(5);
        (await RunAsync("SELECT COUNT(*) FROM sys.indexes WHERE [name] = N'IX_FactFindVersionGoals_GoalId';")).ShouldBe(1);
    }

    [TestCase("", "")]
    [TestCase("[SituationStatedOn], [SavingsPerYearAmount], [SavingsPerYearCurrency], [SituationNote]", "'2026-12-23', 0, 'NZD', N'Single.'")]
    [TestCase("[SituationStatedOn]", "'2026-12-23'")]
    [TestCase("[NeedsStatedOn], [Needs], [ExperienceStatedOn], [Experience]", "'2026-12-23', N'Long term.', '2026-12-23', N'None.'")]
    public async Task AVersionInsideTheChecks_Inserts(string columns, string values)
    {
        (await CountAsync($"{World()}{Version(columns: columns, values: values)}", "FactFindVersions")).ShouldBe(1);
    }

    [TestCase("[NeedsStatedOn]", "'2026-12-23'", "CK_FactFindVersions_Needs")]
    [TestCase("[Needs]", "N'Long term.'", "CK_FactFindVersions_Needs")]
    [TestCase("[ExperienceStatedOn]", "'2026-12-23'", "CK_FactFindVersions_Experience")]
    [TestCase("[Experience]", "N'None.'", "CK_FactFindVersions_Experience")]
    [TestCase("[SituationNote]", "N'Single.'", "CK_FactFindVersions_Situation")]
    [TestCase("[SavingsPerYearAmount], [SavingsPerYearCurrency]", "1, 'NZD'", "CK_FactFindVersions_Situation")]
    [TestCase("[SituationStatedOn], [SavingsPerYearAmount]", "'2026-12-23', 1", "CK_FactFindVersions_SavingsPerYear")]
    [TestCase("[SituationStatedOn], [SavingsPerYearCurrency]", "'2026-12-23', 'NZD'", "CK_FactFindVersions_SavingsPerYear")]
    [TestCase("[SituationStatedOn], [SavingsPerYearAmount], [SavingsPerYearCurrency]", "'2026-12-23', -1, 'NZD'",
        "CK_FactFindVersions_SavingsPerYearAmount")]
    [TestCase("[SituationStatedOn], [SavingsPerYearAmount], [SavingsPerYearCurrency]", "'2026-12-23', 1, 'XXX'",
        "FK_FactFindVersions_Currencies_SavingsPerYearCurrency")]
    public async Task AVersionOutsideTheChecks_Violates(string columns, string values, string constraint)
    {
        await ShouldViolate($"{World()}{Version(columns: columns, values: values)}", 547, constraint);
    }

    [Test]
    public async Task AVersionNumberBelow1_ViolatesTheCheck_AndTheSameNumberTwice_TheKey()
    {
        await ShouldViolate($"{World()}{Version("0")}", 547, "CK_FactFindVersions_Number");
        await ShouldViolate($"{World()}{Version()}{Version()}", 2627, "UQ_FactFindVersions_FactFindId_Number");
    }

    [Test]
    public async Task ASecondFactFindOfOneCustomer_ViolatesTheKey()
    {
        await ShouldViolate($"{World()}{FactFindRow}", 2627, "UQ_FactFinds_CustomerId");
    }

    [TestCase("0, 0, N'Salary', 0.0001, 'NZD'")]
    [TestCase("0, 3, N'Mortgage', 420000, 'AUD'")]
    public async Task ALineInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Version()}{Line(values)}", "FactFindLines")).ShouldBe(1);
    }

    [TestCase("0, -1, N'Salary', 1, 'NZD'", "CK_FactFindLines_Kind")]
    [TestCase("0, 4, N'Salary', 1, 'NZD'", "CK_FactFindLines_Kind")]
    [TestCase("0, 0, N'Salary', 0, 'NZD'", "CK_FactFindLines_Amount")]
    [TestCase("0, 0, N'Salary', -1, 'NZD'", "CK_FactFindLines_Amount")]
    [TestCase("-1, 0, N'Salary', 1, 'NZD'", "CK_FactFindLines_Position")]
    [TestCase("0, 0, N'Salary', 1, 'XXX'", "FK_FactFindLines_Currencies_Currency")]
    public async Task ALineOutsideTheChecks_Violates(string values, string constraint)
    {
        await ShouldViolate($"{World()}{Version()}{Line(values)}", 547, constraint);
    }

    [Test]
    public async Task TwoLinesAtOnePosition_ViolateTheKey()
    {
        const string values = "0, 0, N'Salary', 1, 'NZD'";
        await ShouldViolate($"{World()}{Version()}{Line(values)}{Line(values)}", 2627, "UQ_FactFindLines_VersionId_Position");
    }

    [TestCase("0, N'Retire', NULL, NULL, NULL, 0")]
    [TestCase("0, N'Retire', 0.0001, 'NZD', '2051-06-30', 2")]
    public async Task AGoalInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Version()}{Goal()}{VersionGoal(values)}", "FactFindVersionGoals")).ShouldBe(1);
    }

    [TestCase("0, N'Retire', 1, NULL, NULL, 0", "CK_FactFindVersionGoals_AmountCurrency")]
    [TestCase("0, N'Retire', NULL, 'NZD', NULL, 0", "CK_FactFindVersionGoals_AmountCurrency")]
    [TestCase("0, N'Retire', 0, 'NZD', NULL, 0", "CK_FactFindVersionGoals_Amount")]
    [TestCase("0, N'Retire', 1, 'XXX', NULL, 0", "FK_FactFindVersionGoals_Currencies_Currency")]
    [TestCase("0, N'Retire', NULL, NULL, NULL, 3", "CK_FactFindVersionGoals_Importance")]
    [TestCase("0, N'Retire', NULL, NULL, NULL, -1", "CK_FactFindVersionGoals_Importance")]
    [TestCase("-1, N'Retire', NULL, NULL, NULL, 0", "CK_FactFindVersionGoals_Position")]
    public async Task AGoalOutsideTheChecks_Violates(string values, string constraint)
    {
        await ShouldViolate($"{World()}{Version()}{Goal()}{VersionGoal(values)}", 547, constraint);
    }

    [Test]
    public async Task AGoalTwiceInAVersion_AndTwoGoalsAtOnePosition_ViolateTheirKeys()
    {
        await ShouldViolate(
            $"{World()}{Version()}{Goal()}{VersionGoal("0, N'A', NULL, NULL, NULL, 0")}{VersionGoal("1, N'A', NULL, NULL, NULL, 0")}",
            2627, "PK_FactFindVersionGoals");
        await ShouldViolate(
            $"{World()}{Version()}{Goal()}{VersionGoal("0, N'A', NULL, NULL, NULL, 0")}{Goal()}{VersionGoal("0, N'B', NULL, NULL, NULL, 0")}",
            2627, "UQ_FactFindVersionGoals_VersionId_Position");
    }

    [Test]
    public async Task EfRoundTrip_KeepsAFactFindThroughChanges_OfItsLinesAndTheOrderOfItsGoals()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FactFindsEf");
        await db.ApplyAllAsync();
        (await db.ReadAsync("SELECT 1 FROM sys.tables WHERE [name] = N'FactFinds'")).Count.ShouldBe(1);
        var ids = (await db.ReadAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
            SELECT @a_tenant, @a_customer, @a_adviser;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, customerId, adviserId) = (ids[0], ids[1], ids[2]);
        var at = new DateTimeOffset(2026, 12, 23, 1, 15, 0, TimeSpan.Zero);
        var factFind = FactFind.Open(tenantId, customerId, adviserId, at);
        factFind.Record(
            new FactFindContent(
                new FactFindSituation(Day, [Entry("Salary", 95000m), Entry("Rent", 5000.1234m)], new FactFindAmount(6000m, "NZD"), "Single."),
                new FactFindText(Day, "Long term."),
                new FactFindText(Day, "A growth fund."),
                new FactFindGoals(Day, [Goal("A"), Goal("B"), Goal("C")])),
            adviserId,
            at);
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.FactFinds.Add(factFind);
            Stamp(factFind);
            await context.SaveChangesAsync();
        }

        var goals = factFind.WorkingVersion.GoalsInOrder().ToDictionary(goal => goal.Name, goal => goal.Goal.PublicId);
        var version = factFind.RowVersion;

        // Each write is loaded again: the goals change their order, one goes, one comes, and the lines shrink and grow.
        foreach (var (lines, names) in new (string[] Lines, string[] Names)[]
                 {
                     (["Salary"], ["C", "B", "A"]),
                     (["Pension", "Rent", "Dividends"], ["A", "D", "C"]),
                     ([], ["C", "A"]),
                     (["Salary"], [])
                 })
        {
            await using (var context = OpenDb(db.ConnectionString))
            {
                var stored = await Load(context, customerId);
                stored.Record(
                    new FactFindContent(
                        lines.Length == 0 ? null : new FactFindSituation(Day, lines.Select(name => Entry(name, 1m)).ToList(), null, null),
                        null,
                        null,
                        names.Length == 0
                            ? null
                            : new FactFindGoals(Day, names.Select(name => Goal(name, goals.TryGetValue(name, out var id) ? id : null)).ToList())),
                    adviserId,
                    at.AddDays(1));
                Stamp(stored);
                context.Entry(stored).State = EntityState.Modified;
                await context.SaveChangesAsync();
            }

            await using (var context = OpenDb(db.ConnectionString))
            {
                var stored = await Load(context, customerId);
                stored.RowVersion.ShouldNotBe(version);
                version = stored.RowVersion;
                stored.WorkingVersion.Number.ShouldBe(1);
                stored.WorkingVersion.UpdatedAt.ShouldBe(at.AddDays(1));
                stored.WorkingVersion.Needs.ShouldBeNull();
                stored.WorkingVersion.SavingsPerYear.ShouldBeNull();
                stored.WorkingVersion.LinesInOrder().Select(line => (line.Name, line.Amount))
                    .ShouldBe(lines.Select(name => (name, Money.Create(1m, "NZD"))));
                var read = stored.WorkingVersion.GoalsInOrder();
                read.Select(goal => goal.Name).ShouldBe(names);
                stored.Goals.Count.ShouldBe(names.Length);
                foreach (var goal in read.Where(goal => goals.ContainsKey(goal.Name)))
                {
                    goal.Goal.PublicId.ShouldBe(goals[goal.Name]);
                }
            }
        }

        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [FactFindGoals]), (SELECT COUNT(*) FROM [FactFindLines])"))
            .Single().ShouldBe([0, 1]);
    }

    private static FactFindLineEntry Entry(string name, decimal amount) => new(FactFindLineKind.Income, name, amount, "NZD");

    private static FactFindGoalEntry Goal(string name, Guid? id = null) =>
        new(id, name, new FactFindAmount(40000m, "NZD"), new DateOnly(2051, 6, 30), GoalImportance.Important);

    private static Task<FactFind> Load(ApplicationDbContext context, int customerId) =>
        context.FactFinds
            .Include(row => row.Goals)
            .Include(row => row.Versions).ThenInclude(version => version.Lines)
            .Include(row => row.Versions).ThenInclude(version => version.Goals)
            .SingleAsync(row => row.CustomerId == customerId);

    private static void Stamp(FactFind factFind)
    {
        factFind.CreatedBy ??= "test";
        factFind.WorkingVersion.CreatedBy ??= "test";
        foreach (var goal in factFind.Goals)
        {
            goal.CreatedBy ??= "test";
        }
    }

    private static async Task ShouldViolate(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(number);
    }

    /// <summary>How many rows of <paramref name="table"/> the tenant of <paramref name="statement"/> has after it.</summary>
    private static async Task<object?> CountAsync(string statement, string table)
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] = N'{table}';")).ShouldBe(1);
        return await RunAsync($"{statement} SELECT COUNT(*) FROM [{table}] WHERE [TenantId] = @a_tenant;");
    }

    private const string FactFindRow = """
        INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) whose Customer has a fact find.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + FactFindRow + """
        DECLARE @factfind int = SCOPE_IDENTITY();
        DECLARE @version int;
        DECLARE @goal int;

        """;

    private static string Version(string number = "1", string columns = "", string values = "") => $"""
        INSERT INTO [FactFindVersions]
            ([TenantId], [FactFindId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy]{(columns == "" ? "" : ", " + columns)})
        VALUES (@a_tenant, @factfind, {number}, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test'{(values == "" ? "" : ", " + values)});
        SET @version = SCOPE_IDENTITY();

        """;

    /// <summary>A line: the position, the kind, the name, the amount and the currency.</summary>
    private static string Line(string values) => $"""
        INSERT INTO [FactFindLines] ([TenantId], [VersionId], [Position], [Kind], [Name], [Amount], [Currency])
        VALUES (@a_tenant, @version, {values});

        """;

    private static string Goal() => """
        INSERT INTO [FactFindGoals] ([PublicId], [TenantId], [FactFindId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @factfind, SYSDATETIMEOFFSET(), N'test');
        SET @goal = SCOPE_IDENTITY();

        """;

    /// <summary>What the version says of the last goal: the position, the name, the amount, the currency, the day and the
    /// importance.</summary>
    private static string VersionGoal(string values) => $"""
        INSERT INTO [FactFindVersionGoals]
            ([VersionId], [GoalId], [TenantId], [Position], [Name], [Amount], [Currency], [TargetDate], [Importance])
        VALUES (@version, @goal, @a_tenant, {values});

        """;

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
