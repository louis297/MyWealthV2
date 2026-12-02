using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advisory fee accrual §6.1: the schedules and their bands, the runs, the accruals and
/// <c>Accounts.AdvisoryFeeAccruedThrough</c> (script 0070).</summary>
[Parallelizable]
public class AdvisoryFeeAccrualsSchemaTests
{
    private const string Script = "0070_advisory_fee_accruals.sql";

    [Test]
    public void SchemaDirectory_Includes0070Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task ACustodialAccount_KeepsTheDayItWasAccruedThrough()
    {
        (await RunAsync($"""
            {World()}
            UPDATE [Accounts] SET [ValuedThrough] = '2026-11-24', [AdvisoryFeeAccruedThrough] = '2026-11-23' WHERE [Id] = @custodial;
            SELECT CONVERT(nvarchar(10), [AdvisoryFeeAccruedThrough], 23) FROM [Accounts] WHERE [Id] = @custodial;
            """)).ShouldBe("2026-11-23");
    }

    [Test]
    public async Task AnAccruedThroughDate_MayEqualTheValuedThroughDate()
    {
        (await RunAsync($"""
            {World()}
            UPDATE [Accounts] SET [ValuedThrough] = '2026-11-24', [AdvisoryFeeAccruedThrough] = '2026-11-24' WHERE [Id] = @custodial;
            SELECT CONVERT(nvarchar(10), [AdvisoryFeeAccruedThrough], 23) FROM [Accounts] WHERE [Id] = @custodial;
            """)).ShouldBe("2026-11-24");
    }

    [TestCase("@custodial", "'2026-11-24'", "'2026-11-25'")]
    [TestCase("@custodial", "NULL", "'2026-11-23'")]
    [TestCase("@a_bank", "'2026-11-24'", "'2026-11-23'")]
    public async Task AnAccruedThroughDateOutsideTheCheck_Violates(string account, string valuedThrough, string accruedThrough)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            UPDATE [Accounts] SET [ValuedThrough] = {valuedThrough}, [AdvisoryFeeAccruedThrough] = {accruedThrough}
            WHERE [Id] = {account};
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_Accounts_AdvisoryFeeAccruedThrough");
    }

    [Test]
    public async Task AScheduleWithBands_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {InsertSchedule("2026-01-18")}
            {InsertBand("0", "1")}
            {InsertBand("500000", "0.75")}
            SELECT COUNT(*) FROM [AdvisoryFeeBands] WHERE [AdvisoryFeeScheduleId] = @schedule;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ASecondScheduleOfOneCurrencyAndDate_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertSchedule("2026-01-18")}
            {InsertSchedule("2026-01-18", declare: false)}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_AdvisoryFeeSchedules_TenantId_Currency_EffectiveFrom");
    }

    [Test]
    public async Task ASecondBandOfOneFrom_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertSchedule("2026-01-18")}
            {InsertBand("0", "1")}
            {InsertBand("0", "0.5")}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_AdvisoryFeeBands_AdvisoryFeeScheduleId_FromAmount");
    }

    [TestCase("-1", "1", "CK_AdvisoryFeeBands_FromAmount")]
    [TestCase("0", "-0.1", "CK_AdvisoryFeeBands_RatePercent")]
    [TestCase("0", "100.0001", "CK_AdvisoryFeeBands_RatePercent")]
    public async Task ABandOutsideTheChecks_Violates(string from, string rate, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertSchedule("2026-01-18")}
            {InsertBand(from, rate)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    public async Task ARunOfTheShape_Inserts(int trigger, bool ranBy)
    {
        (await RunAsync($"""
            {World()}
            {InsertRun(trigger, ranBy)}
            SELECT [Trigger] FROM [AdvisoryFeeRuns] WHERE [Id] = @run;
            """)).ShouldBe(trigger);
    }

    [TestCase(0, true, "0, 0, 0, 0", "CK_AdvisoryFeeRuns_RanBy")]
    [TestCase(1, false, "0, 0, 0, 0", "CK_AdvisoryFeeRuns_RanBy")]
    [TestCase(3, true, "0, 0, 0, 0", "CK_AdvisoryFeeRuns_Trigger")]
    [TestCase(0, false, "-1, 0, 0, 0", "CK_AdvisoryFeeRuns_Counts")]
    [TestCase(0, false, "1, -1, 0, 0", "CK_AdvisoryFeeRuns_Counts")]
    [TestCase(0, false, "1, 0, -1, 0", "CK_AdvisoryFeeRuns_Counts")]
    [TestCase(0, false, "1, 0, 2, 3", "CK_AdvisoryFeeRuns_Counts")]
    public async Task ARunOutsideTheChecks_Violates(int trigger, bool ranBy, string counts, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRun(trigger, ranBy, counts)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task AnAccrual_Inserts()
    {
        (await RunAsync($"""
            {Accrued()}
            {InsertAccrual("600000", "15.75342466")}
            SELECT [Amount] FROM [AdvisoryFeeAccruals] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldBe(15.75342466m);
    }

    [Test]
    public async Task ASecondAccrualOfOneAccountAndDay_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Accrued()}
            {InsertAccrual("600000", "15.75342466")}
            {InsertAccrual("600000", "15.75342466")}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_AdvisoryFeeAccruals_AccountId_AccrualDate");
    }

    [TestCase("0", "15.75342466", "CK_AdvisoryFeeAccruals_Value")]
    [TestCase("600000", "0", "CK_AdvisoryFeeAccruals_Amount")]
    [TestCase("600000", "-1", "CK_AdvisoryFeeAccruals_Amount")]
    public async Task AnAccrualOutsideTheChecks_Violates(string value, string amount, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Accrued()}
            {InsertAccrual(value, amount)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task EfRead_KeepsTheScheduleTheRunAndTheAccrual()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("AdvisoryFeeAccrualsEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {Accrued(ranBy: true)}
            {InsertAccrual("600000", "15.75342466", complete: "0")}
            DECLARE @accrual bigint = SCOPE_IDENTITY();
            UPDATE [Accounts] SET [AdvisoryFeeAccruedThrough] = '2026-11-23' WHERE [Id] = @custodial;
            SELECT @accrual, @run, @schedule, @valuation, @custodial;
            """)).Single();
        var accrualId = Convert.ToInt64(row[0]);
        var runId = Convert.ToInt32(row[1]);
        var scheduleId = Convert.ToInt32(row[2]);
        var valuationId = Convert.ToInt64(row[3]);
        var accountId = Convert.ToInt32(row[4]);

        await using var context = OpenDb(db.ConnectionString);
        var accrual = await context.Set<AdvisoryFeeAccrual>().AsNoTracking().SingleAsync(item => item.Id == accrualId);
        accrual.ShouldSatisfyAllConditions(
            item => item.AccountId.ShouldBe(accountId),
            item => item.Date.ShouldBe(new DateOnly(2026, 11, 23)),
            item => item.StoredValuationId.ShouldBe(valuationId),
            item => item.Value.ShouldBe(600000m),
            item => item.Complete.ShouldBeFalse(),
            item => item.AdvisoryFeeScheduleId.ShouldBe(scheduleId),
            item => item.EffectiveRatePercent.ShouldBe(0.9583m),
            item => item.Amount.ShouldBe(15.75342466m),
            item => item.AdvisoryFeeRunId.ShouldBe(runId));

        var schedule = await context.Set<AdvisoryFeeSchedule>().AsNoTracking().Include(item => item.BandRows)
            .SingleAsync(item => item.Id == scheduleId);
        schedule.Currency.ShouldBe("NZD");
        schedule.EffectiveFrom.ShouldBe(new DateOnly(2026, 1, 18));
        schedule.RowVersion.ShouldNotBeEmpty();
        schedule.BandRows.OrderBy(band => band.FromAmount).Select(band => (band.FromAmount, band.RatePercent))
            .ShouldBe([(0m, 1m), (500000m, 0.75m)]);

        var run = await context.Set<AdvisoryFeeRun>().AsNoTracking().SingleAsync(item => item.Id == runId);
        run.Trigger.ShouldBe(AdvisoryFeeRunTrigger.Manual);
        run.ThroughDate.ShouldBe(new DateOnly(2026, 11, 24));
        run.RanByUserId.ShouldNotBeNull();

        (await context.Accounts.AsNoTracking().Where(item => item.Id == accountId)
                .Select(item => EF.Property<DateOnly?>(item, "AdvisoryFeeAccruedThrough")).SingleAsync())
            .ShouldBe(new DateOnly(2026, 11, 23));
    }

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) whose brokerage account is
    /// made Custodial with a deposit reference, in <c>@custodial</c>.</summary>
    private static string World()
    {
        var code = Guid.NewGuid().ToString("N")[..12];
        return $"""
            {ScratchSchemaDatabase.TenantRows("a", code)}
            UPDATE [Accounts] SET [CustodyMode] = 1, [DepositReference] = UPPER(LEFT(N'{code}', 9)) WHERE [Id] = @a_brokerage;
            DECLARE @custodial int = @a_brokerage;
            """;
    }

    /// <summary>The world with a schedule <c>@schedule</c> and its bands, a run <c>@run</c> and a stored valuation
    /// <c>@valuation</c> of <c>@custodial</c> for 2026-11-23, valued through that day.</summary>
    private static string Accrued(bool ranBy = false) => $"""
        {World()}
        {InsertSchedule("2026-01-18")}
        {InsertBand("0", "1")}
        {InsertBand("500000", "0.75")}
        {InsertRun(ranBy ? 1 : 0, ranBy)}
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2026-11-23', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @vrun int = SCOPE_IDENTITY();
        INSERT INTO [StoredValuations]
            ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @custodial, '2026-11-23', 'NZD', 600000, 0, 600000, 1, 0, @vrun, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        UPDATE [Accounts] SET [ValuedThrough] = '2026-11-23' WHERE [Id] = @custodial;
        """;

    /// <summary>An NZD schedule of tenant <c>a</c> in <c>@schedule</c>.</summary>
    private static string InsertSchedule(string effectiveFrom, bool declare = true) => $"""
        INSERT INTO [AdvisoryFeeSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, 'NZD', '{effectiveFrom}', SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        {(declare ? "DECLARE @schedule int = SCOPE_IDENTITY();" : "SET @schedule = SCOPE_IDENTITY();")}
        """;

    private static string InsertBand(string from, string rate) => $"""
        INSERT INTO [AdvisoryFeeBands] ([TenantId], [AdvisoryFeeScheduleId], [FromAmount], [RatePercent])
        VALUES (@a_tenant, @schedule, {from}, {rate});
        """;

    /// <summary>A run of tenant <c>a</c> through 2026-11-24 in <c>@run</c>.</summary>
    private static string InsertRun(int trigger, bool ranBy, string counts = "0, 0, 0, 0") => $"""
        INSERT INTO [AdvisoryFeeRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, '2026-11-24', {trigger}, {(ranBy ? "@a_adviser" : "NULL")}, SYSDATETIMEOFFSET(), {counts},
                SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @run int = SCOPE_IDENTITY();
        """;

    /// <summary>An accrual of <c>@custodial</c> for 2026-11-23 on <c>@valuation</c>, <c>@schedule</c> and <c>@run</c>.</summary>
    private static string InsertAccrual(string value, string amount, string complete = "1") => $"""
        INSERT INTO [AdvisoryFeeAccruals]
            ([TenantId], [AccountId], [AccrualDate], [StoredValuationId], [Value], [Complete], [AdvisoryFeeScheduleId],
             [EffectiveRatePercent], [Amount], [AdvisoryFeeRunId], [AccruedAt])
        VALUES (@a_tenant, @custodial, '2026-11-23', @valuation, {value}, {complete}, @schedule, 0.9583, {amount}, @run,
                SYSDATETIMEOFFSET());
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
