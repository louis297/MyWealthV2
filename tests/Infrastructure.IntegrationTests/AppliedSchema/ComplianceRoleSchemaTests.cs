using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Compliance-role §6: the role ComplianceOfficer (5) in the role shape of <c>Users</c> and the setting
/// <c>ComplianceReserved</c> of a Tenant (script 0092).</summary>
[Parallelizable]
public class ComplianceRoleSchemaTests
{
    private const string Script = "0092_compliance_role.sql";

    [Test]
    public void SchemaDirectory_Includes0092Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AnOfficerWithATenantAndNoAdviser_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Officer("@a_tenant", "NULL")}
            SELECT COUNT(*) FROM [Users] WHERE [TenantId] = @a_tenant AND [Role] = 5;
            """)).ShouldBe(1);
    }

    [TestCase("NULL", "NULL")]
    [TestCase("@a_tenant", "@a_adviser")]
    public async Task AnOfficerOfAnotherShape_ViolatesTheCheck(string tenant, string adviser)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Officer(tenant, adviser)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_Users_RoleShape");
    }

    [Test]
    public async Task TheTenantsTheScriptMet_DoNotReserveCompliance_AndANewOneDefaultsToFalse()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("ComplianceReservedTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "kept"));
        await db.ApplyAllAsync();
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("b", "later"));

        var rows = await db.ReadAsync("SELECT [Code], [ComplianceReserved] FROM [Tenants] ORDER BY [Code];");
        rows.Count.ShouldBe(2);
        rows[0].ShouldBe(new object[] { "kept", false });
        rows[1].ShouldBe(new object[] { "later", false });
    }

    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    private static string Officer(string tenant, string adviser) => $"""
        INSERT INTO [AspNetUsers] ([Id], [EmailConfirmed], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount], [TenantId])
        VALUES (N'officer', 1, 0, 0, 0, 0, {tenant});
        INSERT INTO [Users] ([PublicId], [TenantId], [Name], [Email], [Role], [Status], [AdviserId], [IdentityUserId], [Created], [LastModified])
        VALUES (NEWID(), {tenant}, N'Officer', N'officer@example.test', 5, 1, {adviser}, N'officer', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET());

        """;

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
