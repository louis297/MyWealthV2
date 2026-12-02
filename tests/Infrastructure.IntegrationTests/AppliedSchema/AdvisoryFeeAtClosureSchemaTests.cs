using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advisory fee at account closure §6.1: the Account of a closure run with the trigger <c>AccountClosure</c>, and
/// the advisory fee a closure collected and waived (script 0072).</summary>
[Parallelizable]
public class AdvisoryFeeAtClosureSchemaTests
{
    private const string Script = "0072_advisory_fee_at_closure.sql";

    [Test]
    public void SchemaDirectory_Includes0072Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AClosureRunWithItsAccountAndPerson_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {InsertRun(2, "@a_adviser", "@a_bank")}
            SELECT [AccountId] FROM [AdvisoryFeeRuns] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldNotBeNull();
    }

    [TestCase(2, "@a_adviser", "NULL", "CK_AdvisoryFeeRuns_Account")]
    [TestCase(0, "NULL", "@a_bank", "CK_AdvisoryFeeRuns_Account")]
    [TestCase(1, "@a_adviser", "@a_bank", "CK_AdvisoryFeeRuns_Account")]
    [TestCase(2, "NULL", "@a_bank", "CK_AdvisoryFeeRuns_RanBy")]
    [TestCase(3, "@a_adviser", "NULL", "CK_AdvisoryFeeRuns_Trigger")]
    public async Task ARunOutsideTheChecks_Violates(int trigger, string ranBy, string account, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRun(trigger, ranBy, account)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task AClosure_StartsWithNoFeeCollectedOrWaived()
    {
        (await RunAsync($"""
            {World()}
            {InsertClosure(0m)}
            SELECT [AdvisoryFeeCollected] + [AdvisoryFeeWaived] FROM [AccountClosures] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldBe(0m);
    }

    [Test]
    public async Task AClosureWithoutAPayout_KeepsTheFeeItCollectedAndWaived()
    {
        (await RunAsync($"""
            {World()}
            {InsertClosure(0m)}
            DECLARE @closure int = SCOPE_IDENTITY();
            UPDATE [AccountClosures] SET [AdvisoryFeeCollected] = 3.00, [AdvisoryFeeWaived] = 40.84 WHERE [Id] = @closure;
            SELECT [AdvisoryFeeWaived] FROM [AccountClosures] WHERE [Id] = @closure;
            """)).ShouldBe(40.84m);
    }

    [TestCase(0, "[AdvisoryFeeCollected] = -0.01", "CK_AccountClosures_AdvisoryFeeCollected")]
    [TestCase(0, "[AdvisoryFeeWaived] = -0.01", "CK_AccountClosures_AdvisoryFeeWaived")]
    [TestCase(300, "[AdvisoryFeeWaived] = 40.84", "CK_AccountClosures_WaivedWithoutPayout")]
    public async Task AClosureOutsideTheChecks_Violates(int payout, string set, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertClosure(payout)}
            UPDATE [AccountClosures] SET {set} WHERE [Id] = SCOPE_IDENTITY();
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task EfRead_KeepsTheRunsAccountAndTheClosuresAmounts()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("AdvisoryFeeAtClosureEf");
        await db.ApplyAllAsync();
        var ids = (await db.ReadAsync($"""
            {World()}
            {InsertRun(2, "@a_adviser", "@a_bank")}
            DECLARE @run int = SCOPE_IDENTITY();
            {InsertClosure(0m)}
            DECLARE @closure int = SCOPE_IDENTITY();
            UPDATE [AccountClosures] SET [AdvisoryFeeCollected] = 3.00, [AdvisoryFeeWaived] = 40.84 WHERE [Id] = @closure;
            SELECT @run, @closure, @a_bank;
            """)).Single().Select(Convert.ToInt32).ToArray();

        await using var context = OpenDb(db.ConnectionString);
        var run = await context.Set<AdvisoryFeeRun>().AsNoTracking().SingleAsync(row => row.Id == ids[0]);
        (run.Trigger, run.AccountId).ShouldBe((AdvisoryFeeRunTrigger.AccountClosure, (int?)ids[2]));
        var closure = await context.AccountClosures.AsNoTracking().SingleAsync(row => row.Id == ids[1]);
        (closure.AdvisoryFeeCollected, closure.AdvisoryFeeWaived).ShouldBe((3.00m, 40.84m));
    }

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) with a USD client money
    /// account, a nominated bank account <c>@nba</c> of <c>@a_customer</c> and a withdrawal <c>@w</c> of the USD account
    /// <c>@a_bank</c>.</summary>
    private static string World()
    {
        var code = Guid.NewGuid().ToString("N")[..12];
        return $"""
            {ScratchSchemaDatabase.TenantRows("a", code)}
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'K7M3Q9PXB', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """;
    }

    private static string InsertRun(int trigger, string ranBy, string account) => $"""
        INSERT INTO [AdvisoryFeeRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [AccountId], [StartedAt], [AccountsProcessed],
             [AccountsFailed], [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, '2026-11-30', {trigger}, {ranBy}, {account}, SYSDATETIMEOFFSET(), 1, 0, 1, 0, SYSDATETIMEOFFSET(), N'test',
                SYSDATETIMEOFFSET());
        """;

    /// <summary>A closure of <c>@a_bank</c>: <c>InProgress</c> with the withdrawal <c>@w</c> when there is a payout,
    /// <c>Completed</c> without one.</summary>
    private static string InsertClosure(decimal payout) => payout > 0m
        ? $"""
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency],
                 [CashBalanceAtRequest], [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, 0, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD',
                    {payout}, {payout}, @nba, @w, SYSDATETIMEOFFSET(), N'test');
            """
        : """
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency],
                 [CashBalanceAtRequest], [PayoutAmount], [CompletedAt], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @a_tenant, @a_bank, 1, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD',
                    0, 0, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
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
