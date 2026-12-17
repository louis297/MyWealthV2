using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R1, R23 to R29: the reliance file of a Customer, made for an outward arrangement.</summary>
[Parallelizable]
public class RelianceFileTests : TestBase
{
    public const string Reason = "Harbour Trustees opens a trust for the customer and relies on our identification.";

    public static string Path(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/reliance-file";

    public static Task<HttpResponseMessage> MakeAsync(
        string? token, Guid customerId, Guid? arrangement, bool? copies = null, string? requestedOn = null, string? reason = Reason)
    {
        var body = new Dictionary<string, object?> { ["arrangement"] = arrangement, ["reason"] = reason };
        if (copies is { } withCopies)
        {
            body["copies"] = withCopies;
        }

        if (requestedOn is not null)
        {
            body["requestedOn"] = requestedOn;
        }

        return DueDiligenceHttp.Send(HttpMethod.Post, Path(customerId), token, body);
    }

    /// <summary>The bytes of a reliance file, after the status and the headers of R24 are checked.</summary>
    public static async Task<byte[]> BytesAsync(HttpResponseMessage response, Guid customerId, string extension)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, System.Text.Encoding.UTF8.GetString(bytes.Take(2000).ToArray()));
        response.Content.Headers.ContentType!.MediaType.ShouldBe(extension == "pdf" ? "application/pdf" : "application/zip");
        var disposition = response.Content.Headers.ContentDisposition!;
        disposition.DispositionType.ShouldBe("attachment");
        disposition.FileName!.Trim('"').ShouldBe($"reliance-file-{customerId:D}-{DateTime.UtcNow:yyyyMMdd}.{extension}");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        return bytes;
    }

    /// <summary>Ned's record, verified in person from a passport by Ann, submitted, and approved and rated by Tess, with an
    /// outward arrangement for Harbour.</summary>
    internal static async Task<(NominatedWorld World, Guid Party, Guid Outward)> ApprovedWithOutwardAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync(name, code);
        var outward = await RelianceFixture.ArrangementAsync(world.TenantAdmin.AccessToken, RelianceDirection.Outward);
        return (world, party, outward);
    }

    [Test]
    public void TheFileName_HasTheCustomerAndTheDay()
    {
        Application.DueDiligence.Reliance.MakeRelianceFileCommandHandler
            .FileName(Guid.Parse("c0c0c0c0-0000-4000-8000-000000000001"), new DateTimeOffset(2027, 5, 5, 2, 40, 0, TimeSpan.Zero), "pdf")
            .ShouldBe("reliance-file-c0c0c0c0-0000-4000-8000-000000000001-20270505.pdf");
    }

    [Test]
    public async Task ATenantAdmin_MakesAPdf_WithTheIdentityAndTheVerification_AndNothingTheFirmDecided()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var customer = world.Customer.PublicId;

        var pdf = FileHttp.Text(await BytesAsync(await MakeAsync(world.TenantAdmin.AccessToken, customer, outward), customer, "pdf"));

        pdf.ShouldContain("Reliance file");
        pdf.ShouldContain("For: Harbour Trustees Limited");
        pdf.ShouldContain(DueDiligenceHttp.FamilyName);
        pdf.ShouldContain(DueDiligenceHttp.DateOfBirth);
        pdf.ShouldContain("V1, InPerson");
        pdf.ShouldContain("****4321");
        pdf.ShouldNotContain(Number);
        pdf.ShouldNotContain(DecisionHttp.RatingReason);
        pdf.ShouldNotContain("Tess Admin");
        pdf.ShouldNotContain("Ann Adviser");
        pdf.ShouldNotContain(Reason);
    }

    [Test]
    public async Task AFileMade_WritesARowWithTheFormTheArrangementAndTheDayAsked_AndTheListReturnsBothForms()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;
        await FileHttp.BytesAsync(await FileHttp.MakeAsync(admin, customer), customer, "pdf");

        await BytesAsync(await MakeAsync(admin, customer, outward, requestedOn: "2026-12-10"), customer, "pdf");

        var exports = await FileHttp.ExportsAsync(admin, customer);
        exports.Length.ShouldBe(2);
        var reliance = exports[0];
        reliance.GetProperty("form").GetString().ShouldBe("Reliance");
        reliance.GetProperty("arrangement").GetProperty("id").GetGuid().ShouldBe(outward);
        reliance.GetProperty("arrangement").GetProperty("firmName").GetString().ShouldBe(RelianceFixture.Harbour);
        reliance.GetProperty("requestedOn").GetString().ShouldBe("2026-12-10");
        reliance.GetProperty("reason").GetString().ShouldBe(Reason);
        reliance.GetProperty("copies").GetBoolean().ShouldBeFalse();
        var whole = exports[1];
        whole.GetProperty("form").GetString().ShouldBe("Whole");
        whole.GetProperty("arrangement").ValueKind.ShouldBe(JsonValueKind.Null);
        whole.GetProperty("requestedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        (await RelianceFixture.GetAsync(admin, outward)).GetProperty("filesMade").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task AnInwardArrangement_AnEndedOne_OneOfAnotherTenant_AndNone_Answer400AtTheArrangement()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var admin = world.TenantAdmin.AccessToken;
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var inward = await RelianceFixture.ArrangementAsync(admin);
        var rowVersion = (await RelianceFixture.GetAsync(admin, outward)).GetProperty("rowVersion").GetString();
        (await DueDiligenceHttp.Send(HttpMethod.Post, RelianceFixture.EndPath(outward), admin,
            new { endedOn = "2026-12-01", note = "Harbour no longer relies on us.", rowVersion })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var other = await RelianceFixture.ArrangementAsync(south.TenantAdmin.AccessToken, RelianceDirection.Outward);

        foreach (var arrangement in new Guid?[] { inward, outward, other, Guid.NewGuid(), null })
        {
            (await ErrorKeysAsync(await MakeAsync(admin, world.Customer.PublicId, arrangement))).ShouldBe(["Arrangement"]);
        }

        (await FileHttp.ExportsAsync(admin, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARecordThatIsNotApproved_Answers400AtTheStatus()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var outward = await RelianceFixture.ArrangementAsync(world.TenantAdmin.AccessToken, RelianceDirection.Outward);

        (await ErrorKeysAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, outward))).ShouldBe(["Status"]);
    }

    [TestCase("reason", null, "Reason")]
    [TestCase("reason", "  ", "Reason")]
    [TestCase("requestedOn", "10 December 2026", "RequestedOn")]
    [TestCase("copies", "yes", "Copies")]
    public async Task AFieldThatBreaksItsRule_Answers400AtIt(string field, string? value, string key)
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var body = new Dictionary<string, object?> { ["arrangement"] = outward, ["reason"] = Reason, [field] = value };

        var response = await DueDiligenceHttp.Send(HttpMethod.Post, Path(world.Customer.PublicId), world.TenantAdmin.AccessToken, body);

        (await ErrorKeysAsync(response)).ShouldBe([key]);
    }

    [Test]
    public async Task AFieldTheRuleDoesNotName_Answers400()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();

        var response = await DueDiligenceHttp.Send(HttpMethod.Post, Path(world.Customer.PublicId), world.TenantAdmin.AccessToken,
            new { arrangement = outward, reason = Reason, form = "Reliance" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AnAdviserAndACustomer_Get403_NoBearer401_AndACustomerOfAnotherTenant404()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var (south, _, southOutward) = await ApprovedWithOutwardAsync("South Advisory", "south-advisory");

        (await MakeAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, outward)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MakeAsync(world.CustomerToken.AccessToken, world.Customer.PublicId, outward)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MakeAsync(null, world.Customer.PublicId, outward)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await MakeAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, southOutward)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AnOfficer_MakesOne_ForAVerificationByReliance_AndItSaysOnWhom()
    {
        var (world, party) = await RecordedWorldAsync();
        var (_, officer) = await RelianceFixture.OfficerAsync(world.Tenant);
        var inward = await RelianceFixture.ArrangementAsync(officer);
        var outward = await RelianceFixture.ArrangementAsync(officer, RelianceDirection.Outward);
        await AddVerificationAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party, VerificationByRelianceTests.ByReliance(inward));
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(officer, world.Customer.PublicId);

        var pdf = FileHttp.Text(await BytesAsync(await MakeAsync(officer, world.Customer.PublicId, outward), world.Customer.PublicId, "pdf"));

        pdf.ShouldContain("V1, Reliance");
        pdf.ShouldContain("Kauri Wealth Limited, ReportingEntity");
        pdf.ShouldContain("NotRequested");
    }
}
