using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.VerificationByRelianceTests;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R17 to R20, R32: the verification records of a verification by reliance.</summary>
[Parallelizable]
public class VerificationRecordsTests : TestBase
{
    public static string RequestPath(Guid customerId, Guid verificationId) =>
        $"{DueDiligenceHttp.Path(customerId)}/verifications/{verificationId}/records/request";

    public static string ReceivePath(Guid customerId, Guid verificationId) =>
        $"{DueDiligenceHttp.Path(customerId)}/verifications/{verificationId}/records/receive";

    public static async Task RequestAsync(string token, Guid customerId, Guid verificationId, string requestedOn = "2026-12-05")
    {
        var response = await Send(HttpMethod.Post, RequestPath(customerId, verificationId), token, new { requestedOn });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    public static async Task ReceiveAsync(
        string token, Guid customerId, Guid verificationId, Guid[] documents, string? note = null, string receivedOn = "2026-12-07")
    {
        var response = await Send(HttpMethod.Post, ReceivePath(customerId, verificationId), token, new { receivedOn, documents, note });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    /// <summary>A world with Ned's record whose name and date of birth Ann verified by reliance on Kauri.</summary>
    private static async Task<(NominatedWorld World, Guid Party, Guid Arrangement, Guid Verification)> ReliedWorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await RecordedWorldAsync(name, code);
        var arrangement = await RelianceFixture.ArrangementAsync(world.TenantAdmin.AccessToken);
        var verification = await AddVerificationAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, party, ByReliance(arrangement));
        return (world, party, arrangement, verification);
    }

    private static JsonElement Records(JsonElement evidence) =>
        Verifications(evidence).Single(row => row.GetProperty("method").GetString() == "Reliance")
            .GetProperty("reliance").GetProperty("records");

    private static JsonElement Party(JsonElement item) => item.GetProperty("parties")[0];

    [Test]
    public async Task TheRecords_StartNotRequested_AndARequest_MakesThemAwaited()
    {
        var (world, _, arrangement, verification) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        Records(await GetEvidenceAsync(token, customer)).GetProperty("state").GetString().ShouldBe("NotRequested");

        await RequestAsync(token, customer, verification);

        var evidence = await GetEvidenceAsync(token, customer);
        var records = Records(evidence);
        records.GetProperty("state").GetString().ShouldBe("Requested");
        records.GetProperty("requestedOn").GetString().ShouldBe("2026-12-05");
        records.GetProperty("requestedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        records.GetProperty("requestedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        records.GetProperty("receivedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        records.GetProperty("documents").GetArrayLength().ShouldBe(0);
        Party(evidence).GetProperty("relianceRecordsAwaited").GetBoolean().ShouldBeTrue();
        Party(await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("relianceRecordsAwaited").GetBoolean().ShouldBeTrue();
        var item = await RelianceFixture.GetAsync(token, arrangement);
        item.GetProperty("verificationsInForce").GetInt32().ShouldBe(1);
        item.GetProperty("recordsAwaited").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task AReceiptWithADocument_PutsItInEvidence_AndTheRecordsAreNoLongerAwaited()
    {
        var (world, party, arrangement, verification) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await RequestAsync(token, customer, verification);
        var passport = await AddDocumentAsync(token, customer, party);

        await ReceiveAsync(token, customer, verification, [passport]);

        var evidence = await GetEvidenceAsync(token, customer);
        var records = Records(evidence);
        records.GetProperty("state").GetString().ShouldBe("Received");
        records.GetProperty("receivedOn").GetString().ShouldBe("2026-12-07");
        records.GetProperty("receivedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        records.GetProperty("documents").EnumerateArray().Select(row => row.GetGuid()).ShouldBe([passport]);
        Verifications(evidence).Single().GetProperty("documents").EnumerateArray().Select(row => row.GetGuid()).ShouldBe([passport]);
        Documents(evidence).Single().GetProperty("inEvidence").GetBoolean().ShouldBeTrue();
        Party(evidence).GetProperty("relianceRecordsAwaited").GetBoolean().ShouldBeFalse();
        var removal = await Send(HttpMethod.Delete, DocumentPath(customer, passport), token);
        removal.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(removal)).ShouldBe("document_in_evidence");
        var item = await RelianceFixture.GetAsync(token, arrangement);
        item.GetProperty("verificationsInForce").GetInt32().ShouldBe(1);
        item.GetProperty("recordsAwaited").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task AReceiptWithoutARequest_AndWithANoteOnly_IsTaken()
    {
        var (world, _, _, verification) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;

        await ReceiveAsync(token, world.Customer.PublicId, verification, [], "Kauri sent the report of its check.");

        var records = Records(await GetEvidenceAsync(token, world.Customer.PublicId));
        records.GetProperty("state").GetString().ShouldBe("Received");
        records.GetProperty("requestedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        records.GetProperty("note").GetString().ShouldBe("Kauri sent the report of its check.");
    }

    [Test]
    public async Task AReceiptWithNoDocumentAndNoNote_Answers400AtTheNote()
    {
        var (world, _, _, verification) = await ReliedWorldAsync();

        var response = await Send(HttpMethod.Post, ReceivePath(world.Customer.PublicId, verification), world.AdviserToken.AccessToken,
            new { receivedOn = "2026-12-07", documents = Array.Empty<Guid>() });

        (await ErrorKeysAsync(response)).ShouldBe(["Note"]);
    }

    [Test]
    public async Task BothCalls_AreTaken_OnASubmittedRecord_AndChangeNotItsRowVersion_AndTheRecordIsApprovedWithRecordsAwaited()
    {
        var (world, party, _, verification) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(token, customer);
        var before = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, customer));

        await RequestAsync(token, customer, verification);

        DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, customer)).ShouldBe(before);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);
        var passport = await AddDocumentAsync(token, customer, party);
        await ReceiveAsync(token, customer, verification, [passport]);
        var item = await DueDiligenceHttp.GetAsync(token, customer);
        item.GetProperty("status").GetString().ShouldBe("Approved");
        DueDiligenceHttp.RowVersionOf(item).ShouldBe(DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, customer)));
    }

    [Test]
    public async Task ARequestTwice_OnAWithdrawnVerification_AndOnAnotherMethod_Answer400AtTheRecords()
    {
        var (world, _, _, verification) = await ReliedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var (ready, _, inPerson) = await DecisionHttp.ReadyWorldAsync("South Advisory", "south-advisory");
        await RequestAsync(token, customer, verification);

        (await ErrorKeysAsync(await Send(HttpMethod.Post, RequestPath(customer, verification), token, new { requestedOn = "2026-12-05" })))
            .ShouldBe(["Records"]);
        (await ErrorKeysAsync(await Send(HttpMethod.Post, RequestPath(ready.Customer.PublicId, inPerson), ready.TenantAdmin.AccessToken,
            new { requestedOn = "2026-12-05" }))).ShouldBe(["Records"]);
        (await WithdrawAsync(token, customer, verification)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ErrorKeysAsync(await Send(HttpMethod.Post, ReceivePath(customer, verification), token,
            new { receivedOn = "2026-12-07", note = "Came." }))).ShouldBe(["Records"]);
    }

    [TestCase("2026-12-04", "ReceivedOn")]
    [TestCase("7 December 2026", "ReceivedOn")]
    public async Task AReceiptBeforeItsRequest_OrOnNoDay_Answers400AtReceivedOn(string receivedOn, string key)
    {
        var (world, _, _, verification) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        await RequestAsync(token, world.Customer.PublicId, verification);

        var response = await Send(HttpMethod.Post, ReceivePath(world.Customer.PublicId, verification), token,
            new { receivedOn, note = "Came." });

        (await ErrorKeysAsync(response)).ShouldBe([key]);
    }

    [Test]
    public async Task ARequestOnNoDay_Answers400AtRequestedOn()
    {
        var (world, _, _, verification) = await ReliedWorldAsync();

        var response = await Send(HttpMethod.Post, RequestPath(world.Customer.PublicId, verification), world.AdviserToken.AccessToken,
            new { requestedOn = (string?)null });

        (await ErrorKeysAsync(response)).ShouldBe(["RequestedOn"]);
    }

    [Test]
    public async Task AReceiptOfADocumentOfAnotherParty_OrOneItRestsOnAlready_Answers400AtTheDocuments()
    {
        var (world, party, _, _) = await ReliedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var passport = await AddDocumentAsync(token, customer, party);
        var body = ByReliance(await RelianceFixture.ArrangementAsync(world.TenantAdmin.AccessToken, firmName: "Other Firm"));
        body["documents"] = new[] { passport };
        var withPassport = await AddVerificationAsync(token, customer, party, body);
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var southDocument = await AddDocumentAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty);

        foreach (var document in new[] { passport, southDocument, Guid.NewGuid() })
        {
            var response = await Send(HttpMethod.Post, ReceivePath(customer, withPassport), token,
                new { receivedOn = "2026-12-07", documents = new[] { document } });
            (await ErrorKeysAsync(response)).ShouldBe(["Documents"]);
        }
    }

    [Test]
    public async Task AVerificationOfAnotherCustomer_AnotherAdviser_AndAnotherTenant_Answer404_AndACustomer403()
    {
        var (world, _, _, verification) = await ReliedWorldAsync();
        var (south, _, _, southVerification) = await ReliedWorldAsync("South Advisory", "south-advisory");
        var bob = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bob Two", "bob2@north-advisory.example", "Password1!", world.Tenant.Id);
        var bobToken = (await TestApp.IssueAccessTokenAsync(bob)).AccessToken;
        var body = new { requestedOn = "2026-12-05" };

        (await Send(HttpMethod.Post, RequestPath(world.Customer.PublicId, southVerification), world.TenantAdmin.AccessToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Post, RequestPath(world.OtherCustomer.PublicId, verification), world.TenantAdmin.AccessToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Post, RequestPath(world.Customer.PublicId, verification), bobToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Post, ReceivePath(world.Customer.PublicId, verification), south.TenantAdmin.AccessToken,
            new { receivedOn = "2026-12-07", note = "Came." })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Post, RequestPath(world.Customer.PublicId, verification), world.CustomerToken.AccessToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, RequestPath(world.Customer.PublicId, verification), null, body))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
