using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-document §6: the catalog row of the Advice Document (script 0100), granted to nobody, and no document for the
/// advice given before it.</summary>
[Parallelizable]
public class AdviceDocumentSchemaTests
{
    private const string Script = "0100_advice_document.sql";

    [Test]
    public async Task Apply_AddsTheCatalogRow_MadeByAnEventOnly()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [PublicId], [Name], [Scope], [AllowedTriggers], [IsActive]
            FROM [Reports] WHERE [Code] = N'customer-advice-document'
            """);

        rows.Select(row => ((Guid)row[0], (string)row[1], (string)row[2], (string)row[3], (bool)row[4]))
            .ShouldBe([(Guid.Parse("b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45"), "Advice Document", "Customer", """["event"]""", true)]);
    }

    [Test]
    public async Task Apply_GrantsItToNobody_MakesNoExecution_AndRunAgainLeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), Script);
        File.Exists(path).ShouldBeTrue();
        await using var db = await ScratchSchemaDatabase.CreateAsync("AdviceDocumentExisting");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]));

        await db.ApplyAllAsync();
        await db.ExecuteAsync(await File.ReadAllTextAsync(path));

        (await db.ReadAsync("SELECT COUNT(*) FROM [Reports] WHERE [Code] = N'customer-advice-document'")).Single()[0].ShouldBe(1);
        (await db.ReadAsync("SELECT COUNT(*) FROM [TenantReports]")).Single()[0].ShouldBe(0);
        (await db.ReadAsync("SELECT COUNT(*) FROM [ReportExecutions]")).Single()[0].ShouldBe(0);
    }
}
