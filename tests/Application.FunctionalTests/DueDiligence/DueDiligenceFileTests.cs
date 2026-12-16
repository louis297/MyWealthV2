using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.FileHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R1, R3, R14 to R18, R20: the due diligence file of a Customer as a PDF, made
/// in the request by a TenantAdmin, and the record of each file made.</summary>
[Parallelizable]
public class DueDiligenceFileTests : TestBase
{
    [Test]
    public async Task AFileOfAnApprovedRecord_IsAPdfWithTheHeadersOfR15_ThatPrintsTheRecord()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();

        var text = await PdfTextAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        text.ShouldContain("Due diligence file");
        text.ShouldContain($"Customer: {world.Customer.Name}");
        text.ShouldContain($"Customer id: {world.Customer.PublicId}");
        text.ShouldContain($"Made for: {Reason}");
        text.ShouldContain("by Tess Admin");
        text.ShouldContain("Submission 1, Approved");
        text.ShouldContain("Low (Low)");
        text.ShouldContain("Passport");
        text.ShouldContain("What to know about this file");
    }

    [Test]
    public async Task AFileOfARecordInPreparation_AndOfACustomerWithNoRecord_AreMade()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await PdfTextAsync(admin, world.Customer.PublicId)).ShouldContain("Never approved");
        (await PdfTextAsync(admin, world.OtherCustomer.PublicId)).ShouldContain("No due diligence record");
    }

    [Test]
    public async Task EachFile_IsRecorded_WithTheReason_AndASecondCallMakesASecondRow_ListedNewestFirst()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        await BytesAsync(await MakeAsync(admin, world.Customer.PublicId, reason: "  Annual audit. "), world.Customer.PublicId, "pdf");
        await BytesAsync(await MakeAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId, copies: false), world.Customer.PublicId, "pdf");

        var exports = await ExportsAsync(admin, world.Customer.PublicId);
        exports.Length.ShouldBe(2);
        exports[0].GetProperty("madeBy").GetProperty("name").GetString().ShouldBe("Tia Admin");
        exports[0].GetProperty("reason").GetString().ShouldBe(Reason);
        exports[0].GetProperty("copies").GetBoolean().ShouldBeFalse();
        exports[0].GetProperty("copiesIncluded").GetInt32().ShouldBe(0);
        exports[0].GetProperty("copiesMissing").GetInt32().ShouldBe(0);
        exports[0].GetProperty("madeAt").GetString()!.ShouldEndWith("Z");
        exports[1].GetProperty("madeBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        exports[1].GetProperty("reason").GetString().ShouldBe("Annual audit.");
        (await StoredExportsAsync(world.Customer.Id)).Count.ShouldBe(2);
    }

    [Test]
    public async Task AFile_PrintsTheFilesMadeBefore_AndNotItself()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        await BytesAsync(await MakeAsync(admin, world.Customer.PublicId, reason: "Annual audit."), world.Customer.PublicId, "pdf");

        var text = await PdfTextAsync(admin, world.Customer.PublicId);

        text.ShouldContain("Annual audit.");
        text.Split(Reason).Length.ShouldBe(3, "the reason is in the header and in section 9 only");
    }

    [TestCase(null)]
    [TestCase(" ")]
    public async Task AFileWithoutAReason_IsRefusedAtReason_AndNothingIsRecorded(string? reason)
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();

        (await DecisionHttp.ErrorsAtAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, reason: reason), "Reason"))
            .ShouldBe([DueDiligenceFileExport.ReasonMessage]);
        (await StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task CopiesThatAreNoBoolean_AndAnotherField_AreRefused()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var path = Path(world.Customer.PublicId);

        (await DecisionHttp.ErrorsAtAsync(
                await DueDiligenceHttp.Send(HttpMethod.Post, path, admin, new { reason = Reason, copies = "yes" }), "Copies"))
            .ShouldNotBeEmpty();
        (await DueDiligenceHttp.Send(HttpMethod.Post, path, admin, new { reason = Reason, other = 1 })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnAdviser_ACustomer_AndASystemAdmin_Get403_AndNoBearerIs401()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.CustomerToken.AccessToken, system.AccessToken })
        {
            (await MakeAsync(token, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await DueDiligenceHttp.Send(HttpMethod.Get, ExportsPath(world.Customer.PublicId), token)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden);
        }

        (await MakeAsync(null, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ExportsPath(world.Customer.PublicId), null)).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnotherTenant_AnUnknownId_AndAnIdThatIsNotACustomer_Are404_AndNothingIsRecorded()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var other = south.TenantAdmin.AccessToken;

        (await MakeAsync(other, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ExportsPath(world.Customer.PublicId), other)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await MakeAsync(world.TenantAdmin.AccessToken, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MakeAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
    }
}
