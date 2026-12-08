using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Customer-statement §6: the four firm details on <c>Tenants</c> (script 0075).</summary>
[Parallelizable]
public class TenantsFirmDetailsSchemaTests
{
    private const string FirmDetailsScript = "0075_firm_details.sql";

    [Test]
    public void SchemaDirectory_Includes0075Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(FirmDetailsScript);
    }

    [TestCase("FirmName", 200)]
    [TestCase("FirmAddress", 400)]
    [TestCase("FirmContact", 200)]
    [TestCase("FirmNote", 200)]
    public async Task Apply_AddsANullableNvarcharColumn(string column, int length)
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, $"""
            SELECT DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME = N'Tenants' AND COLUMN_NAME = N'{column}'
            """);

        rows.Count.ShouldBe(1);
        (rows[0][0], rows[0][1], rows[0][2]).ShouldBe(("nvarchar", (object)length, "YES"));
    }

    [Test]
    public async Task ATenantStoredBeforeTheScript_HasNoFirmDetails()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FirmDetailsBefore");
        await db.ApplyBeforeAsync(FirmDetailsScript);
        await db.ExecuteAsync("""
            INSERT INTO [Tenants] ([PublicId], [Name], [Code], [Created], [LastModified], [ReportingCurrency])
            VALUES (NEWID(), N'Earlier', N'earlier', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 'NZD');
            """);

        await db.ApplyAllAsync();

        var rows = await db.ReadAsync("SELECT [FirmName], [FirmAddress], [FirmContact], [FirmNote] FROM [Tenants] WHERE [Code] = N'earlier'");
        rows.Single().ShouldAllBe(value => value is DBNull);
    }

    [Test]
    public async Task TheScript_RunAgain_ChangesNothing()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FirmDetailsAgain");
        await db.ApplyAllAsync();

        await db.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), FirmDetailsScript)));

        var rows = await db.ReadAsync("""
            SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME = N'Tenants' AND COLUMN_NAME IN (N'FirmName', N'FirmAddress', N'FirmContact', N'FirmNote')
            """);
        rows.Single()[0].ShouldBe(4);
    }

    [Test]
    public async Task TheFirmDetails_AreStoredAndReadBack()
    {
        await using var scratch = await ScratchSchemaDatabase.CreateAsync("FirmDetailsRoundTrip");
        await scratch.ApplyAllAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(scratch.ConnectionString).Options;

        await using (var db = new ApplicationDbContext(options))
        {
            var tenant = Tenant.Create("Firm Details", "firm-details", await db.Set<Currency>().SingleAsync(currency => currency.Code == "NZD"));
            tenant.SetFirmDetails(FirmDetails.Create(null, "1 Example Street\nWellington 6011", "Ask us", "Demo firm."));
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        await using (var db = new ApplicationDbContext(options))
        {
            var tenant = await db.Tenants.SingleAsync(row => row.Code == "firm-details");
            tenant.FirmDetails.ShouldBe(new FirmDetails(null, "1 Example Street\nWellington 6011", "Ask us", "Demo firm."));
        }
    }
}
