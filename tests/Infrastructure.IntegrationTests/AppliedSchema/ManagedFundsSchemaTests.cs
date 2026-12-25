using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Common;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Managed funds §6: the <c>ManagedFunds</c> table, the owner of an Account, the fund on a bank account and on a
/// safekeeping account, the receipt of an entitlement, and the two widened CHECKs of a statement line (script 0104).</summary>
[Parallelizable]
public class ManagedFundsSchemaTests
{
    private const string Script = "0104_managed_funds.sql";

    [Test]
    public void SchemaDirectory_Includes0104Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheTable_IsThere_AndEmpty()
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync("SELECT COUNT(*) FROM [ManagedFunds];")).ShouldBe(0);
    }

    /// <summary>§6: every FK is RESTRICT, and each FK column to a tenant row leads an index.</summary>
    [Test]
    public async Task TheNewForeignKeys_AreRestrict_AndTheirColumnsLeadAnIndex()
    {
        const string added = """
            (N'FK_ManagedFunds_Tenants_TenantId', N'FK_ManagedFunds_Currencies_BaseCurrency',
             N'FK_Accounts_ManagedFunds_TenantId_ManagedFundId', N'FK_ClientMoneyAccounts_ManagedFunds_TenantId_ManagedFundId',
             N'FK_SafekeepingAccounts_ManagedFunds_TenantId_ManagedFundId',
             N'FK_CorporateActionEntitlements_BankStatementLines_TenantId_ReceiptLineId',
             N'FK_Accounts_Users_TenantId_CustomerId')
            """;

        (await RunAsync($"""
            SELECT COUNT(*) FROM sys.foreign_keys
            WHERE [name] IN {added} AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(7);
        (await RunAsync($"""
            SELECT STRING_AGG(CONCAT(t.[name], N'.', c.[name]), N', ')
            FROM sys.foreign_keys k
            JOIN sys.foreign_key_columns fk ON fk.[constraint_object_id] = k.[object_id]
            JOIN sys.tables t ON t.[object_id] = fk.[parent_object_id]
            JOIN sys.columns c ON c.[object_id] = fk.[parent_object_id] AND c.[column_id] = fk.[parent_column_id]
            WHERE k.[name] IN {added} AND c.[name] IN (N'ManagedFundId', N'ReceiptLineId')
              AND NOT EXISTS (
                  SELECT 1 FROM sys.index_columns i
                  WHERE i.[object_id] = c.[object_id] AND i.[column_id] = c.[column_id] AND i.[key_ordinal] = 1);
            """)).ShouldBe(DBNull.Value);
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public async Task IsActive_FollowsTheStatus(int status, bool active)
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"{World()}{Fund(status: status)} SELECT [IsActive] FROM [ManagedFunds] WHERE [Id] = @fund;"))
            .ShouldBe(active);
    }

    [TestCase(-1)]
    [TestCase(2)]
    public Task AnUnknownStatus_Violates(int status) =>
        ShouldViolate($"{World()}{Fund(status: status)}", 547, "CK_ManagedFunds_Status");

    [Test]
    public Task AnUnknownBaseCurrency_Violates() =>
        ShouldViolate($"{World()}{Fund(currency: "XXX")}", 547, "FK_ManagedFunds_Currencies_BaseCurrency");

    /// <summary>R4: one name per Tenant without regard to case, Open or Closed.</summary>
    [Test]
    public Task TheSameName_TwiceInATenant_Violates_IgnoringCase() =>
        ShouldViolate(
            $"{World()}{Fund("North Fund", status: 1)}{Fund("north fund", variable: "other")}", 2627, "UQ_ManagedFunds_TenantId_Name");

    [Test]
    public async Task TheSameName_InTwoTenants_Inserts()
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"""
            {World()}{ScratchSchemaDatabase.TenantRows("b", Code())}
            {Fund()}{Fund(tenant: "@b_tenant", variable: "other")}
            SELECT COUNT(*) FROM [ManagedFunds] WHERE [TenantId] IN (@a_tenant, @b_tenant);
            """)).ShouldBe(2);
    }

    /// <summary>R10: an Account has exactly one owner.</summary>
    [TestCase("@a_customer", "@fund")]
    [TestCase("NULL", "NULL")]
    public Task AnAccountWithTwoOwners_OrNone_Violates(string customer, string fund) =>
        ShouldViolate($"{World()}{Fund()}{Account(customer: customer, fund: fund)}", 547, "CK_Accounts_Owner");

    [Test]
    public async Task AFundAccount_PerCurrency_Inserts()
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"""
            {World()}{Fund()}{Fund("Other", variable: "other")}
            {Account(currency: "NZD", reference: "K7M3Q9PXB")}
            {Account(currency: "USD", reference: "K7M3Q9PXC")}
            {Account(currency: "NZD", fund: "@other", reference: "K7M3Q9PXD")}
            SELECT COUNT(*) FROM [Accounts] WHERE [ManagedFundId] IN (@fund, @other) AND [CustomerId] IS NULL;
            """)).ShouldBe(3);
    }

    /// <summary>R11: a fund has at most one account per currency, Open or Closed.</summary>
    [Test]
    public Task ASecondFundAccount_InACurrency_Violates() =>
        ShouldViolate($"""
            {World()}{Fund()}
            {Account(currency: "NZD", status: 1, reference: "K7M3Q9PXB")}
            {Account(currency: "NZD", reference: "K7M3Q9PXC")}
            """, 2601, "UX_Accounts_ManagedFundId_Currency");

    /// <summary>R11: a fund account is Custodial (1) and Brokerage (2).</summary>
    [TestCase(0, 2, "NULL")]
    [TestCase(1, 0, "'K7M3Q9PXB'")]
    public Task AFundAccount_ThatIsNotACustodialBrokerageAccount_Violates(int custodyMode, int type, string reference) =>
        ShouldViolate($"{World()}{Fund()}{Account(custodyMode: custodyMode, type: type, reference: reference)}", 547, "CK_Accounts_FundAccount");

    /// <summary>R17, R18: one active per pool and currency, the Tenant's own beside each fund's.</summary>
    [TestCase("ClientMoneyAccounts")]
    [TestCase("SafekeepingAccounts")]
    public async Task OneActiveRowPerPool_InACurrency_Inserts(string table)
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"""
            {World()}{Fund()}{Fund("Other", variable: "other")}
            {Outside(table, "NULL")}{Outside(table, "@fund")}{Outside(table, "@other")}
            {Outside(table, "@fund", currency: "USD")}{Outside(table, "@fund", active: 0)}{Outside(table, "@fund", active: 0)}
            SELECT COUNT(*) FROM [{table}] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(6);
    }

    [TestCase("ClientMoneyAccounts")]
    [TestCase("SafekeepingAccounts")]
    public Task ASecondActiveRowOfAFund_InACurrency_Violates(string table) =>
        ShouldViolate(
            $"{World()}{Fund()}{Outside(table, "@fund")}{Outside(table, "@fund")}", 2601, $"UX_{table}_ManagedFundId_Currency_Active");

    [TestCase("ClientMoneyAccounts")]
    [TestCase("SafekeepingAccounts")]
    public async Task ASecondActiveRowOfTheTenant_InACurrency_StillViolates(string table)
    {
        (await TableAsync()).ShouldBe(1);
        await ShouldViolate(
            $"{World()}{Outside(table, "NULL")}{Outside(table, "NULL")}", 2601, $"UX_{table}_TenantId_Currency_Active");
    }

    /// <summary>R17: an account number is active once over both kinds of row.</summary>
    [TestCase("ClientMoneyAccounts")]
    [TestCase("SafekeepingAccounts")]
    public Task AnActiveAccountNumber_OnATenantsRowAndAFunds_Violates(string table) =>
        ShouldViolate(
            $"{World()}{Fund()}{Outside(table, "NULL", number: "N'SIM-ONE'")}{Outside(table, "@fund", number: "N'sim-one'")}",
            2601, $"UX_{table}_AccountNumber_Active");

    /// <summary>R28: the receipt and its amount are stored together.</summary>
    [TestCase("@line", "NULL")]
    [TestCase("NULL", "72")]
    public Task AnEntitlementWithHalfAReceipt_Violates(string line, string amount) =>
        ShouldViolate($"{EntitlementWorld()}{Entitlement(line, amount)}", 547, "CK_CorporateActionEntitlements_Receipt");

    /// <summary>§5: a line is the receipt of one entitlement.</summary>
    [Test]
    public Task OneReceipt_OnTwoEntitlements_Violates() =>
        ShouldViolate(
            $"{EntitlementWorld()}{Entitlement("@line", "72")}{Entitlement("@line", "72", "@a_bank")}",
            2601, "UX_CorporateActionEntitlements_ReceiptLineId");

    [Test]
    public async Task Entitlements_WithAReceipt_AndWithout_Insert()
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"""
            {EntitlementWorld()}{Entitlement("@line", "72.1234")}{Entitlement("NULL", "NULL", "@a_bank")}
            SELECT [ReceivedAmount] FROM [CorporateActionEntitlements] WHERE [ReceiptLineId] = @line;
            """)).ShouldBe(72.1234m);
    }

    /// <summary>R23: the method Interest (8) carries an Account and a Transaction; the reason NoFundAccount is 16.</summary>
    [Test]
    public async Task TheNewMatchMethod_AndTheNewReason_AreAccepted()
    {
        (await TableAsync()).ShouldBe(1);
        (await RunAsync($"""
            {EntitlementWorld()}
            UPDATE [BankStatementLines] SET [Status] = 1, [MatchMethod] = 8, [MatchedAt] = SYSDATETIMEOFFSET(),
                [MatchedAccountId] = @a_bank, [MatchedTransactionId] = @a_buy WHERE [Id] = @line;
            UPDATE [BankStatementLines] SET [Status] = 2, [UnmatchedReason] = 16, [MatchMethod] = NULL, [MatchedAt] = NULL,
                [MatchedAccountId] = NULL, [MatchedTransactionId] = NULL WHERE [Id] = @line;
            SELECT [UnmatchedReason] FROM [BankStatementLines] WHERE [Id] = @line;
            """)).ShouldBe(16);
    }

    /// <summary>§6: no back-fill; the rows the script met belong to a Customer or to the Tenant.</summary>
    [Test]
    public async Task TheRowsTheScriptMet_HaveNoFund()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("ManagedFunds");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", "beforefunds")}
            {OutsideBefore("ClientMoneyAccounts")}{OutsideBefore("SafekeepingAccounts")}
            """);
        await db.ApplyAllAsync();
        (await db.ReadAsync("SELECT [name] FROM sys.tables WHERE [name] = N'ManagedFunds';")).Count.ShouldBe(1);

        (await db.ReadAsync("SELECT COUNT(*) FROM [Accounts] WHERE [CustomerId] IS NOT NULL AND [ManagedFundId] IS NULL;"))[0][0]
            .ShouldBe(2);
        foreach (var table in new[] { "ClientMoneyAccounts", "SafekeepingAccounts" })
        {
            (await db.ReadAsync($"SELECT COUNT(*) FROM [{table}] WHERE [ManagedFundId] IS NULL;"))[0][0].ShouldBe(1);
        }
    }

    /// <summary>R3 to R18: the fund, its account, its bank account and its safekeeping account as EF writes and reads them.</summary>
    [Test]
    public async Task EfRoundTrip_KeepsTheFund_AndEveryRowOfIt()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("ManagedFundsEf");
        await db.ApplyAllAsync();
        var nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
        var tenant = Tenant.Create("Round Trip", Code(), nzd);
        await SaveAsync(db.ConnectionString, tenant);
        var fund = ManagedFund.Open(
            tenant.Id, "North Balanced Fund", nzd, new DateOnly(2027, 2, 1), "Harbour Supervisors Limited", null, new DateOnly(2026, 12, 25));
        await SaveAsync(db.ConnectionString, fund);
        var reference = DepositReference.TryParse("K7M3Q9PXB", out var parsed) ? parsed : throw new InvalidOperationException();
        var account = Domain.Entities.Account.CreateForFund(tenant.Id, fund.Id, "North Balanced Fund NZD", nzd, reference);
        var bank = ClientMoneyAccount.Create(tenant.Id, nzd, "Bank", "Fund", "SIM-NBF-NZD", "simulator", managedFundId: fund.Id);
        var safekeeping = SafekeepingAccount.Create(tenant.Id, nzd, "Custodian", "Fund", "SIM-NBF-CUST", "simulator", managedFundId: fund.Id);
        await SaveAsync(db.ConnectionString, account, bank, safekeeping);

        await using var context = OpenDb(db.ConnectionString);
        var stored = await context.ManagedFunds.AsNoTracking().SingleAsync();
        (stored.PublicId, stored.TenantId, stored.Name, stored.BaseCurrency, stored.StartDate, stored.SupervisorName, stored.CustodianName,
                stored.Status, stored.IsActive)
            .ShouldBe((fund.PublicId, tenant.Id, "North Balanced Fund", "NZD", new DateOnly(2027, 2, 1), "Harbour Supervisors Limited", null,
                ManagedFundStatus.Open, true));
        stored.RowVersion.ShouldNotBeEmpty();
        var storedAccount = await context.Accounts.AsNoTracking().SingleAsync();
        (storedAccount.CustomerId, storedAccount.ManagedFundId, storedAccount.IsFundAccount).ShouldBe((null, fund.Id, true));
        (await context.ClientMoneyAccounts.AsNoTracking().SingleAsync()).ManagedFundId.ShouldBe(fund.Id);
        (await context.SafekeepingAccounts.AsNoTracking().SingleAsync()).ManagedFundId.ShouldBe(fund.Id);
    }

    private static async Task SaveAsync(string connectionString, params BaseAuditableEntity[] rows)
    {
        await using var context = OpenDb(connectionString);
        foreach (var row in rows)
        {
            row.CreatedBy = "test";
        }

        context.AddRange(rows);
        await Should.NotThrowAsync(() => context.SaveChangesAsync());
    }

    private static ApplicationDbContext OpenDb(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connectionString).Options);

    private static string Code() => Guid.NewGuid().ToString("N")[..12];

    private static string World() => ScratchSchemaDatabase.TenantRows("a", Code());

    /// <summary>A managed fund in <c>@{variable}</c>.</summary>
    private static string Fund(
        string name = "Fund", int status = 0, string currency = "NZD", string tenant = "@a_tenant", string variable = "fund") => $"""

        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, N'{name}', '{currency}', '2027-02-01', {status}, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Account(
        string customer = "NULL",
        string fund = "@fund",
        string currency = "NZD",
        int custodyMode = 1,
        int type = 2,
        int status = 0,
        string reference = "K7M3Q9PXB") => $"""

        INSERT INTO [Accounts]
            ([PublicId], [TenantId], [CustomerId], [ManagedFundId], [Name], [Type], [CustodyMode], [Status], [Currency], [DepositReference],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, {fund}, N'Account', {type}, {custodyMode}, {status}, '{currency}',
                {(reference == "NULL" || reference.StartsWith('\'') ? reference : $"'{reference}'")}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A row of one of the two outside-account tables, of the fund in <paramref name="fund"/> or of the Tenant.</summary>
    private static string Outside(
        string table, string fund, string currency = "NZD", int active = 1, string number = "LEFT(CONVERT(nvarchar(36), NEWID()), 34)") => $"""

        INSERT INTO [{table}]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], {Details(table)}, [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {fund}, '{currency}', N'Outside', N'simulator', N'Name', {number}, {active}, SYSDATETIMEOFFSET(), N'test');

        """;

    private static string OutsideBefore(string table) => $"""

        INSERT INTO [{table}]
            ([PublicId], [TenantId], [Currency], {Details(table)}, [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 'NZD', N'Outside', N'simulator', N'Name', N'SIM-1', 1, SYSDATETIMEOFFSET(), N'test');

        """;

    private static string Details(string table) =>
        table == "ClientMoneyAccounts" ? "[BankName], [BankConnection]" : "[CustodianName], [CustodianConnection]";

    /// <summary><see cref="World"/> with an effective corporate action (<c>@action</c>) and a statement line
    /// (<c>@line</c>).</summary>
    private static string EntitlementWorld() => World() + """

        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [Currency], [BankName], [BankConnection], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 'USD', N'Bank', N'simulator', N'Trust', LEFT(CONVERT(nvarchar(36), NEWID()), 34), 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @cma int = SCOPE_IDENTITY();
        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
             [ReceivedAt], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 0, 72, 'USD',
                SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @line int = SCOPE_IDENTITY();
        INSERT INTO [CorporateActions]
            ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @action int = SCOPE_IDENTITY();

        """;

    private static string Entitlement(string line, string amount, string account = "@a_brokerage") => $"""

        INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status], [ReceiptLineId], [ReceivedAmount])
        VALUES (@a_tenant, @action, {account}, 0, {line}, {amount});

        """;

    private static Task<object?> TableAsync() => RunAsync("SELECT COUNT(*) FROM sys.tables WHERE [name] = N'ManagedFunds';");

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
