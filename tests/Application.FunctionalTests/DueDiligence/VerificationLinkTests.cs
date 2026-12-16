using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R27, R28, R30, R33: the link of an electronic verification, stated open or
/// complete, its completion, and <c>linkOpen</c> on the staff read and the evidence read.</summary>
[Parallelizable]
public class VerificationLinkTests : TestBase
{
    private const string NoOpenLinkMessage = "The verification has no open link.";

    private static readonly IdentityCheckFinding Matched = new(
        "Sample passport register", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null);

    /// <summary>§1.1 step 4: an electronic verification of the name and the date of birth that rests on
    /// <paramref name="check"/>, with a link by <paramref name="mechanism"/>.</summary>
    private static Dictionary<string, object?> Linked(Guid check, string mechanism = "FirstPayment", string? completedOn = null) => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "Electronic",
        ["documents"] = Array.Empty<Guid>(),
        ["identityChecks"] = new[] { check },
        ["link"] = new Dictionary<string, object?>
        {
            ["mechanism"] = mechanism,
            ["note"] = "Casey was told that the first deposit must come from a bank account in their own name.",
            ["completedOn"] = completedOn
        },
        ["verifiedOn"] = "2026-12-16"
    };

    /// <summary>The current UTC day: a completion is of a day up to the day after it.</summary>
    private static readonly string Today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private static string CompletePath(Guid customerId, Guid verificationId) =>
        $"{DueDiligenceHttp.Path(customerId)}/verifications/{verificationId}/link/complete";

    private static Task<HttpResponseMessage> CompleteAsync(
        string? accessToken, Guid customerId, Guid verificationId, string? completedOn = "today",
        string? note = "The Customer's bank statement shows the payment.") =>
        DueDiligenceHttp.Send(HttpMethod.Post, CompletePath(customerId, verificationId), accessToken,
            new Dictionary<string, object?> { ["completedOn"] = completedOn == "today" ? Today : completedOn, ["note"] = note });

    /// <summary>A recorded world whose Customer party is verified by an electronic verification with an open link by
    /// first payment.</summary>
    private static async Task<(NominatedBankAccounts.NominatedWorld World, Guid Party, Guid Verification)> OpenLinkWorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync(name, code);
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var verification = await EvidenceHttp.AddVerificationAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, party, Linked(check));
        return (world, party, verification);
    }

    private static JsonElement VerificationItem(JsonElement evidence, Guid verification) =>
        EvidenceHttp.Verifications(evidence).Single(item => item.GetProperty("id").GetGuid() == verification);

    private static bool StaffLinkOpen(JsonElement record, Guid party) =>
        record.GetProperty("parties").EnumerateArray().Single(entry => entry.GetProperty("id").GetGuid() == party)
            .GetProperty("linkOpen").GetBoolean();

    [Test]
    public async Task AnOpenLink_IsReadWithItsMechanismAndNote_AndThePartyReadsLinkOpen_OnBothReads()
    {
        var (world, party, verification) = await OpenLinkWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        var link = VerificationItem(evidence, verification).GetProperty("link");
        link.EnumerateObject().Select(property => property.Name).ShouldBe(["mechanism", "note", "open", "completed"], ignoreOrder: true);
        link.GetProperty("mechanism").GetString().ShouldBe("FirstPayment");
        link.GetProperty("note").GetString().ShouldStartWith("Casey was told");
        link.GetProperty("open").GetBoolean().ShouldBeTrue();
        link.GetProperty("completed").ValueKind.ShouldBe(JsonValueKind.Null);
        IdentityCheckHttp.Party(evidence, party).GetProperty("linkOpen").GetBoolean().ShouldBeTrue();
        EvidenceHttp.Unverified(IdentityCheckHttp.Party(evidence, party)).ShouldBeEmpty();
        StaffLinkOpen(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId), party).ShouldBeTrue();
    }

    [Test]
    public async Task AVerificationWithNoLink_ReadsLinkNull_AndThePartyNoOpenLink()
    {
        var (world, party, verification) = await DecisionHttp.ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        VerificationItem(evidence, verification).GetProperty("link").ValueKind.ShouldBe(JsonValueKind.Null);
        IdentityCheckHttp.Party(evidence, party).GetProperty("linkOpen").GetBoolean().ShouldBeFalse();
        StaffLinkOpen(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId), party).ShouldBeFalse();
    }

    [Test]
    public async Task ALinkCompleteAtTheWrite_KeepsTheVerifier_AndIsNotOpen()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);

        var verification = await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, party, Linked(check, "Biometric", "2026-12-16"));

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        var completed = VerificationItem(evidence, verification).GetProperty("link").GetProperty("completed");
        completed.GetProperty("on").GetString().ShouldBe("2026-12-16");
        completed.GetProperty("by").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        completed.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        completed.GetProperty("receipt").ValueKind.ShouldBe(JsonValueKind.Null);
        IdentityCheckHttp.Party(evidence, party).GetProperty("linkOpen").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ALinkOnAVerificationThatIsNotElectronic_IsRefusedAtLink()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var body = EvidenceHttp.InPerson(passport);
        body["link"] = new Dictionary<string, object?> { ["mechanism"] = "InPersonVisit", ["note"] = null, ["completedOn"] = null };

        (await DecisionHttp.ErrorsAtAsync(await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, body), "Link"))
            .ShouldBe(["Only an electronic verification takes a link."]);
    }

    [Test]
    public async Task ARecordWithAnOpenLink_IsSubmittedAndApproved_AndACustodialAccountOpens()
    {
        var (world, party, _) = await OpenLinkWorldAsync();

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldNotBe(Guid.Empty);
        var record = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        record.GetProperty("status").GetString().ShouldBe("Approved");
        StaffLinkOpen(record, party).ShouldBeTrue();
    }

    [Test]
    public async Task ACompletion_KeepsTheDayWhoWhenAndTheNote_ClosesTheLink_AndLeavesTheRowVersionOfTheRecord()
    {
        var (world, party, verification) = await OpenLinkWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var before = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        await DecisionHttp.ShouldBeNoContent(
            await CompleteAsync(token, world.Customer.PublicId, verification, note: "  Paid from their own account.  "));

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        var link = VerificationItem(evidence, verification).GetProperty("link");
        link.GetProperty("open").GetBoolean().ShouldBeFalse();
        var completed = link.GetProperty("completed");
        completed.GetProperty("on").GetString().ShouldBe(Today);
        completed.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        completed.GetProperty("at").ValueKind.ShouldBe(JsonValueKind.String);
        completed.GetProperty("note").GetString().ShouldBe("Paid from their own account.");
        completed.GetProperty("receipt").ValueKind.ShouldBe(JsonValueKind.Null);
        IdentityCheckHttp.Party(evidence, party).GetProperty("linkOpen").GetBoolean().ShouldBeFalse();
        var record = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
        StaffLinkOpen(record, party).ShouldBeFalse();
        DueDiligenceHttp.RowVersionOf(record).ShouldBe(before);
    }

    [Test]
    public async Task ACompletion_MayBeMadeWhileTheRecordIsSubmitted()
    {
        var (world, _, verification) = await OpenLinkWorldAsync();
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await DecisionHttp.ShouldBeNoContent(await CompleteAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification));
    }

    [Test]
    public async Task ASecondCompletion_OneOfAWithdrawnVerification_AndOneOfAVerificationWithNoLink_AreRefusedAtLink()
    {
        var (world, party, verification) = await OpenLinkWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var unlinked = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.ElectronicCheck());
        var withdrawn = await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, party,
            Linked(await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched)));
        (await EvidenceHttp.WithdrawAsync(token, world.Customer.PublicId, withdrawn)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DecisionHttp.ShouldBeNoContent(await CompleteAsync(token, world.Customer.PublicId, verification));

        foreach (var id in new[] { verification, unlinked, withdrawn })
        {
            (await DecisionHttp.ErrorsAtAsync(await CompleteAsync(token, world.Customer.PublicId, id), "Link"))
                .ShouldBe([NoOpenLinkMessage]);
        }
    }

    [Test]
    public async Task ACompletionWithoutADay_IsRefusedAtLink()
    {
        var (world, _, verification) = await OpenLinkWorldAsync();

        (await DecisionHttp.ErrorsAtAsync(
                await CompleteAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification, completedOn: null), "Link"))
            .ShouldBe(["CompletedOn is required and must be a date from 1900-01-01 to the day after the current UTC day."]);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AndAVerificationOfAnotherCustomer_AreNotFound()
    {
        var (world, _, verification) = await OpenLinkWorldAsync();
        var otherParty = await EvidenceHttp.RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var other = await EvidenceHttp.AddVerificationAsync(
            world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty,
            Linked(await DueDiligenceFixture.AnswerIdentityCheckAsync(world.OtherCustomer.PublicId, otherParty, Matched)));

        (await CompleteAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CompleteAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CompleteAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        VerificationItem(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId), other)
            .GetProperty("link").GetProperty("open").GetBoolean().ShouldBeTrue();
        verification.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_Gets404_AndTheLinkStaysOpen()
    {
        var (world, _, verification) = await OpenLinkWorldAsync();
        var south = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await CompleteAsync(south.TenantAdmin.AccessToken, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CompleteAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        VerificationItem(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId), verification)
            .GetProperty("link").GetProperty("open").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, _, verification) = await OpenLinkWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await CompleteAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await CompleteAsync(null, world.Customer.PublicId, verification);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
    }
}
