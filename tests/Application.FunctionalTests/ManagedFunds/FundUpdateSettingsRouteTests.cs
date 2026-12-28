using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-update R1, R4 to R6 and R46 (docs/features/fund-update.md): the texts of a fund update, by their routes.</summary>
[Parallelizable]
public class FundUpdateSettingsRouteTests : TestBase
{
    private static readonly string[] Every =
    [
        "schemeName", "description", "riskProfileUrl", "offerRegisterUrl", "currencyHedging", "notes", "keyPersonnel", "statedRiskCategory",
        "preparedUnderActStated", "updatedBy", "updatedAt", "rowVersion"
    ];

    /// <summary>R4: a fund with no record. It has no unit and no account either (R5).</summary>
    [Test]
    public async Task AFundWithNoSettings_ReadsAnEmptyRecord()
    {
        var world = await FundWorld.CreateAsync();

        var item = await ReadAsync(world.Admin, SettingsPath(world.FundId));

        Fields(item).ShouldBe(Every);
        foreach (var field in Every.Except(["keyPersonnel", "preparedUnderActStated"]))
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        item.GetProperty("keyPersonnel").GetArrayLength().ShouldBe(0);
        Flag(item, "preparedUnderActStated").ShouldBe(false);
    }

    [Test]
    public async Task TheFirstWriteAndASecond_AreReadByEachRole()
    {
        var world = await FundWorld.CreateAsync();

        (await PutSettingsAsync(world.Admin, world.FundId, SettingsBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var admin = await FundIncomeDb.InDbAsync(db => db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == world.Tenant.Id && user.Role == UserRole.TenantAdmin).OrderBy(user => user.Id).FirstAsync());
        foreach (var token in new[] { world.Admin, world.Officer, world.System })
        {
            var item = await ReadAsync(token, SettingsPath(world.FundId));
            Fields(item).ShouldBe(Every);
            FundHttp.Text(item, "schemeName").ShouldBe("Demo Wealth Investment Funds");
            FundHttp.Text(item, "offerRegisterUrl").ShouldBe("https://disclose-register.example.test/offers/NBF");
            item.GetProperty("keyPersonnel").GetRawText().ShouldBe(
                """[{"name":"Rua Example","position":"Chief investment officer","positionSince":"1998-10-01","otherPosition":{"title":"Portfolio manager","organisation":"Sample Asset Management Limited","months":52,"current":false}},{"name":"Kit Example","position":"Senior investment analyst","positionSince":"1999-02-01","otherPosition":null}]""");
            item.GetProperty("statedRiskCategory").ValueKind.ShouldBe(JsonValueKind.Null);
            item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(admin.PublicId);
            FundHttp.Text(item.GetProperty("updatedBy"), "name").ShouldBe(admin.Name);
        }

        // R5: the body is the whole record. The second person becomes the first, and the texts are gone.
        var rowVersion = await RowVersionAsync(world);
        (await PutSettingsAsync(world.SecondAdmin, world.FundId, new Dictionary<string, object?>
        {
            ["keyPersonnel"] = new[] { new { name = "Kit Example", position = "Head of investments", positionSince = "1999-02-01" } },
            ["statedRiskCategory"] = new { category = 5, basis = "An index fills the missing years." },
            ["preparedUnderActStated"] = true,
            ["rowVersion"] = rowVersion
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await ReadAsync(world.Admin, SettingsPath(world.FundId));
        new[] { "schemeName", "description", "riskProfileUrl", "offerRegisterUrl" }.ShouldAllBe(field => FundHttp.Text(second, field) == null);
        second.GetProperty("keyPersonnel").GetRawText().ShouldBe(
            """[{"name":"Kit Example","position":"Head of investments","positionSince":"1999-02-01","otherPosition":null}]""");
        second.GetProperty("statedRiskCategory").GetRawText().ShouldBe("""{"category":5,"basis":"An index fills the missing years."}""");
        Flag(second, "preparedUnderActStated").ShouldBe(true);
        FundHttp.Text(second, "rowVersion").ShouldNotBe(rowVersion);
        (await FundIncomeDb.InDbAsync(db => db.FundUpdateSettings.IgnoreQueryFilters().CountAsync())).ShouldBe(1);
    }

    /// <summary>R5: the first write takes no <c>rowVersion</c>, and every later one needs the current one.</summary>
    [Test]
    public async Task TheRowVersion_IsNoneAtFirst_AndTheCurrentOneAfterIt()
    {
        var world = await FundWorld.CreateAsync();
        await FundHttp.ShouldRefuseAsync(
            await PutSettingsAsync(world.Admin, world.FundId, SettingsBody(new { rowVersion = FundChargeHttp.AnyRowVersion })), "RowVersion",
            "The fund has no fund update settings yet: send no RowVersion.");
        (await PutSettingsAsync(world.Admin, world.FundId, SettingsBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var first = await RowVersionAsync(world);

        await FundHttp.ShouldRefuseAsync(
            await PutSettingsAsync(world.Admin, world.FundId, SettingsBody()), "RowVersion", "RowVersion is required: the fund has fund update settings.");
        (await PutSettingsAsync(world.Admin, world.FundId, SettingsBody(new { rowVersion = first }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var stale = await PutSettingsAsync(world.Admin, world.FundId, SettingsBody(new { rowVersion = first }));

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        FundHttp.Text(await FundHttp.JsonAsync(stale, HttpStatusCode.Conflict), "code").ShouldBe("stale_row_version");
    }

    [Test]
    public async Task AFieldOutsideItsShape_IsRefusedAtTheField()
    {
        var world = await FundWorld.CreateAsync();
        var person = new { name = "Kit Example", position = "Analyst", positionSince = "2999-01-01" };

        foreach (var (with, fields) in new (object With, string[] Fields)[]
                 {
                     (new { schemeName = " ", notes = new string('a', 2_001) }, ["Notes", "SchemeName"]),
                     (new { riskProfileUrl = "http://demowealth.example.test", offerRegisterUrl = "offers" }, ["OfferRegisterUrl", "RiskProfileUrl"]),
                     (new { keyPersonnel = Enumerable.Repeat(person, 6) }, ["KeyPersonnel"]),
                     (new { keyPersonnel = new[] { person } }, ["KeyPersonnel[0].PositionSince"]),
                     (new { statedRiskCategory = new { category = 4.5 } }, ["StatedRiskCategory.Basis", "StatedRiskCategory.Category"]),
                     (new { tenantId = world.Tenant.PublicId }, ["TenantId"]),
                     (new { managedFundId = world.FundId }, ["ManagedFundId"]),
                     (new { id = Guid.NewGuid() }, ["Id"])
                 })
        {
            var response = await PutSettingsAsync(world.Admin, world.FundId, SettingsBody(with));

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, string.Join(", ", fields));
            (await CustodialHttp.ErrorsAsync(response)).Keys.Order(StringComparer.Ordinal).ShouldBe(fields);
        }
    }

    [Test]
    public async Task AClosedFund_TakesNoSettings()
    {
        var world = await FundWorld.CreateAsync();
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(await PutSettingsAsync(world.Admin, world.FundId, SettingsBody()), "", "The fund is closed.");
    }

    /// <summary>R1: a TenantAdmin writes; a ComplianceOfficer and a SystemAdmin read; nobody else does either, and another Tenant finds
    /// no fund.</summary>
    [Test]
    public async Task OthersCannotReadOrWriteThem()
    {
        var world = await FundWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");

        foreach (var (token, read, write) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized),
                     (world.Officer, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.System, HttpStatusCode.OK, HttpStatusCode.Forbidden),
                     (world.Adviser, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (world.Customer, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
                     (south.Admin, HttpStatusCode.NotFound, HttpStatusCode.NotFound)
                 })
        {
            (await GetAsync(token, SettingsPath(world.FundId))).StatusCode.ShouldBe(read);
            (await PutSettingsAsync(token, world.FundId, SettingsBody())).StatusCode.ShouldBe(write);
        }
    }

    private static async Task<string> RowVersionAsync(FundWorld world) =>
        FundHttp.Text(await ReadAsync(world.Admin, SettingsPath(world.FundId)), "rowVersion")!;
}
