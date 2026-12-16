using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R15, R23 to R26, R32: a verification that rests on identity checks, an
/// electronic verification with a check or a source, <c>inEvidence</c>, and a document that a pending check
/// names.</summary>
[Parallelizable]
public class IdentityCheckEvidenceTests : TestBase
{
    private const string IdentityChecksMessage =
        "IdentityChecks names a check that is not an answered check of this party's name and date of birth.";

    private static readonly IdentityCheckFinding Matched = new(
        "Sample passport register", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null);

    private static readonly IdentityCheckFinding NotMatched = new(
        "Sample credit file", IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.NotChecked, null);

    /// <summary>An electronic verification of the name and the date of birth that rests on <paramref name="checks"/>,
    /// with no source.</summary>
    private static Dictionary<string, object?> RestingOn(params Guid[] checks) => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "Electronic",
        ["documents"] = Array.Empty<Guid>(),
        ["identityChecks"] = checks,
        ["verifiedOn"] = "2026-12-16"
    };

    private static JsonElement VerificationItem(JsonElement evidence, Guid verification) =>
        EvidenceHttp.Verifications(evidence).Single(item => item.GetProperty("id").GetGuid() == verification);

    [Test]
    public async Task AVerification_RestsOnAnAnsweredCheck_WithNoSource_AndTheCheckReadsInEvidence()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);

        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, RestingOn(check));

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        var item = VerificationItem(evidence, verification);
        item.GetProperty("identityChecks").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([check]);
        item.GetProperty("source").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("method").GetString().ShouldBe("Electronic");
        IdentityCheckHttp.Checks(evidence, party).ShouldHaveSingleItem().GetProperty("inEvidence").GetBoolean().ShouldBeTrue();
        EvidenceHttp.Unverified(IdentityCheckHttp.Party(evidence, party)).ShouldBeEmpty();
    }

    [Test]
    public async Task AVerificationFromBeforeTheChecks_ReadsNoCheck()
    {
        var (world, party, verification) = await DecisionHttp.ReadyWorldAsync();

        var item = VerificationItem(await EvidenceHttp.GetEvidenceAsync(world.AdviserToken.AccessToken, world.Customer.PublicId), verification);

        item.GetProperty("identityChecks").GetArrayLength().ShouldBe(0);
        party.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task AnInPersonVerification_MayRestOnADocumentAndACheck()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var licence = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var body = EvidenceHttp.InPerson(licence);
        body["identityChecks"] = new[] { check };

        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, body);

        VerificationItem(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), verification)
            .GetProperty("identityChecks").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([check]);
    }

    [Test]
    public async Task AnElectronicVerification_WithNoCheckAndNoSource_IsRefusedAtSource_AndOneWithATypedSourceIsRecordedAsBefore()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var neither = EvidenceHttp.ElectronicCheck();
        neither.Remove("source");
        neither.Remove("sourceReference");

        (await DecisionHttp.ErrorsAtAsync(await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, neither), "Source"))
            .ShouldBe(["An electronic verification names an identity check or a source."]);
        (await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.ElectronicCheck()))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task APendingCheck_ACancelledOne_OneOfAnotherParty_AndAnUnknownId_CannotBeNamed()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;
        var pending = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);
        var cancelled = await IdentityCheckHttp.AddStoredCheckAsync(world.Customer.PublicId, party, world.Adviser.Id, cancelled: true);
        var otherParty = await EvidenceHttp.RecordAsync(token, world.OtherCustomer.PublicId);
        var other = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.OtherCustomer.PublicId, otherParty, Matched);

        foreach (var check in new[] { pending, cancelled, other, Guid.NewGuid() })
        {
            (await DecisionHttp.ErrorsAtAsync(
                    await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, RestingOn(check)), "IdentityChecks"))
                .ShouldBe([IdentityChecksMessage]);
        }

        EvidenceHttp.Verifications(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACheck_OfANameThatChanged_ReadsNotOfTheParticulars_AndCannotBeNamed()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["familyName"] = "Leeworthy-Ngata";
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        IdentityCheckHttp.Checks(evidence, party).ShouldHaveSingleItem().GetProperty("matchesParticulars").GetBoolean().ShouldBeFalse();
        (await DecisionHttp.ErrorsAtAsync(
                await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, RestingOn(check)), "IdentityChecks"))
            .ShouldBe([IdentityChecksMessage]);
    }

    [Test]
    public async Task ACheckWithNotMatchedResults_MayBeNamed_AndAnAnsweredCheckAlone_ChangesNothingInUnverified()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, NotMatched);

        EvidenceHttp.Unverified(IdentityCheckHttp.Party(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party))
            .ShouldBe(["Name", "DateOfBirth"]);
        await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, RestingOn(check));

        EvidenceHttp.Unverified(IdentityCheckHttp.Party(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party))
            .ShouldBeEmpty();
    }

    [Test]
    public async Task ACheck_OnAVerificationOfTheAddressAlone_IsRefused()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var body = RestingOn(check);
        body["verifies"] = new[] { "Address" };

        (await DecisionHttp.ErrorsAtAsync(await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, body), "IdentityChecks"))
            .ShouldBe(["An identity check supports a verification of the name or the date of birth."]);
    }

    [Test]
    public async Task ADocumentThatAPendingCheckNames_IsNotRemoved_AndAfterTheCancel_ItIs_AndTheCheckReadsItRemoved()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var check = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport);

        var held = await EvidenceHttp.Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(world.Customer.PublicId, passport), token);
        held.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await EvidenceHttp.CodeAsync(held)).ShouldBe("document_in_evidence");
        (await EvidenceHttp.StoredDocumentAsync(passport)).Number.ShouldBe(EvidenceHttp.Number);

        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, check));
        await DecisionHttp.ShouldBeNoContent(
            await EvidenceHttp.Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(world.Customer.PublicId, passport), token));

        var document = IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party)
            .ShouldHaveSingleItem().GetProperty("document");
        (document.GetProperty("id").GetGuid(), document.GetProperty("type").GetString(), document.GetProperty("removed").GetBoolean())
            .ShouldBe((passport, "Passport", true));
        document.GetProperty("issuingCountry").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ACopyOfADocumentThatAPendingCheckNames_IsRemovedAsBefore()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var copy = await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, passport);
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport);

        await DecisionHttp.ShouldBeNoContent(
            await EvidenceHttp.Send(HttpMethod.Delete, EvidenceHttp.FilePath(world.Customer.PublicId, passport, copy), token));
    }

    [Test]
    public async Task ADecidedSubmission_KeepsTheChecksOfTheVerificationsItRestsOn()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, RestingOn(check));
        await DecisionHttp.SubmitAsync(token, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var record = (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!;
        var decided = record.Submissions.Single(submission => submission.Number == 1);
        decided.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        decided.RestsOn.Select(row => row.VerificationId).ShouldContain(await DecisionHttp.VerificationIdAsync(verification));
        VerificationItem(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), verification)
            .GetProperty("identityChecks").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([check]);
    }
}
