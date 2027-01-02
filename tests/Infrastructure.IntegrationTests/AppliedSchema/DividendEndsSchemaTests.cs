using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Dividends §6.3: the columns and the checks of a dividend that two people end (script 0115).</summary>
[Parallelizable]
public class DividendEndsSchemaTests
{
    private const string Script = "0115_dividend_ends.sql";
    private const string Proposal = "[EndReason] = N'Cancelled', [EndProposedByUserId] = @a_adviser, [EndProposedAt] = SYSDATETIMEOFFSET()";
    private const string End = Proposal + ", [EndedByUserId] = @a_customer, [EndedAt] = SYSDATETIMEOFFSET()";
    private const string Cancelled = "[Status] = 3, [CancelledAt] = SYSDATETIMEOFFSET()";

    [Test]
    public void SchemaDirectory_Includes0115Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>R67 to R69: a proposal on a dividend that is effective; an end that leaves it effective, applied, or cancelled with the
    /// time at which it went ex.</summary>
    [TestCase(Proposal)]
    [TestCase(End)]
    [TestCase(End + ", [Status] = 2, [AppliedAt] = SYSDATETIMEOFFSET()")]
    [TestCase(End + ", " + Cancelled)]
    public async Task AProposalOrAnEnd_IsStored(string set)
    {
        TheScriptIsThere();
        (await RunAsync($"{World()} UPDATE [CorporateActions] SET {set} WHERE [Id] = @action; SELECT @@ROWCOUNT;")).ShouldBe(1);
    }

    [TestCase("[EndReason] = N'Cancelled'", "CK_CorporateActions_End")]
    [TestCase("[EndProposedByUserId] = @a_adviser, [EndProposedAt] = SYSDATETIMEOFFSET()", "CK_CorporateActions_End")]
    [TestCase("[EndedByUserId] = @a_customer, [EndedAt] = SYSDATETIMEOFFSET()", "CK_CorporateActions_End")]
    [TestCase(Proposal + ", [EndedAt] = SYSDATETIMEOFFSET()", "CK_CorporateActions_End")]
    [TestCase(Proposal + ", [EndedByUserId] = @a_adviser, [EndedAt] = SYSDATETIMEOFFSET()", "CK_CorporateActions_End")]
    [TestCase(Cancelled, "CK_CorporateActions_EffectiveAt")]
    [TestCase(End + ", " + Cancelled + ", [EffectiveAt] = NULL", "CK_CorporateActions_EffectiveAt")]
    [TestCase("[Status] = 0", "CK_CorporateActions_EffectiveAt")]
    public async Task AnActionOutsideTheChecks_Violates(string set, string constraint)
    {
        TheScriptIsThere();
        await ShouldViolateAsync($"{World()} UPDATE [CorporateActions] SET {set} WHERE [Id] = @action;", constraint);
    }

    [Test]
    public async Task OnlyADividend_IsEnded()
    {
        TheScriptIsThere();
        await ShouldViolateAsync($"""
            {World()}
            UPDATE [CorporateActions]
            SET [Kind] = 0, [RatioNew] = 2, [RatioHeld] = 1, [AmountPerShare] = NULL, [TaxSource] = NULL, [ImputationCreditPerShare] = NULL,
                [ForeignTaxRatePercent] = NULL, {Proposal}
            WHERE [Id] = @action;
            """, "CK_CorporateActions_End");
    }

    /// <summary>R68: the reason Ended (3), on an entitlement of a dividend with no receipt.</summary>
    [Test]
    public async Task AnEntitlement_IsEnded_OnlyWhenItIsOfADividend()
    {
        TheScriptIsThere();
        (await RunAsync($"{World()} {Entitlement(reason: 3)} SELECT @@ROWCOUNT;")).ShouldBe(1);
        await ShouldViolateAsync($"{World()} {Entitlement(reason: 3, figures: "NULL, NULL, NULL, NULL")}", "CK_CorporateActionEntitlements_Ended");
        await ShouldViolateAsync($"{World()} {Entitlement(reason: 4)}", "CK_CorporateActionEntitlements_Reason");
    }

    /// <summary>R69: a dividend that was ended with nothing booked leaves the ex-date free for the right one.</summary>
    [Test]
    public async Task ADividendThatWasEndedAndCancelled_LeavesItsExDateFree()
    {
        TheScriptIsThere();
        (await RunAsync($"""
            {World()}
            UPDATE [CorporateActions] SET {End}, {Cancelled} WHERE [Id] = @action;
            {Dividend}
            SELECT @@ROWCOUNT;
            """)).ShouldBe(1);
    }

    private static void TheScriptIsThere() => new DividendEndsSchemaTests().SchemaDirectory_Includes0115Script();

    /// <summary>A tenant (<c>@a_*</c>) with a dividend entered by hand that went ex, <c>@action</c>.</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        {Dividend}
        DECLARE @action int = SCOPE_IDENTITY();
        """;

    private const string Dividend = """
        INSERT INTO [CorporateActions]
            ([PublicId], [TenantId], [InstrumentId], [Kind], [AmountPerShare], [TaxSource], [ImputationCreditPerShare],
             [ForeignTaxRatePercent], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_instrument, 3, 7.20, 0, 0, 0, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        """;

    private static string Entitlement(int reason, string figures = "100, 720, 0, 0") => $"""
        INSERT INTO [CorporateActionEntitlements]
            ([TenantId], [CorporateActionId], [AccountId], [Status], [Reason], [PostedAt], [EntitledQuantity], [GrossAmount], [ImputationCredit], [ForeignTax])
        VALUES (@a_tenant, @action, @a_brokerage, 2, {reason}, SYSDATETIMEOFFSET(), {figures});
        """;

    private static async Task ShouldViolateAsync(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));
        exception.Number.ShouldBe(547, exception.Message);
        exception.Message.ShouldContain(constraint);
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
