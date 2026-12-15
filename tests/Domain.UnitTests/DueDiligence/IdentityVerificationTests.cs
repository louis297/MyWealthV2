using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R23 to R28; due-diligence-enhanced R23 to R25: a verification, what it keeps, its
/// withdrawal and what it covers.</summary>
public class IdentityVerificationTests
{
    private const int Party = 3;
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 1, 33, 0, TimeSpan.Zero);
    private static readonly DateOnly Born = new(1984, 3, 17);

    private static readonly PersonParticulars Jordan =
        PersonParticulars.Create("Jordan", "Mere", "Lee", Born, null, Today);

    private static readonly VerifiedParticular[] Both = [VerifiedParticular.Name, VerifiedParticular.DateOfBirth];

    [Test]
    public void Name_CopiesTheThreeNames_AndNoDateOfBirth()
    {
        var verification = Verify([VerifiedParticular.Name]);

        verification.Verifies.ShouldBe([VerifiedParticular.Name]);
        verification.FirstName.ShouldBe("Jordan");
        verification.MiddleNames.ShouldBe("Mere");
        verification.FamilyName.ShouldBe("Lee");
        verification.DateOfBirth.ShouldBeNull();
    }

    [Test]
    public void DateOfBirth_CopiesTheDay_AndNoName()
    {
        var verification = Verify([VerifiedParticular.DateOfBirth]);

        verification.Verifies.ShouldBe([VerifiedParticular.DateOfBirth]);
        verification.FirstName.ShouldBeNull();
        verification.MiddleNames.ShouldBeNull();
        verification.FamilyName.ShouldBeNull();
        verification.DateOfBirth.ShouldBe(Born);
    }

    [Test]
    public void Both_CopyBoth_WithTheVerifierAndTheDocuments()
    {
        var document = Passport();

        var verification = IdentityVerification.Record(
            7, Party, 11, Jordan, Both, VerificationMethod.InPerson, [document], Today, null, null, null, 5,
            "Alex Adviser", At);

        verification.TenantId.ShouldBe(7);
        verification.PartyId.ShouldBe(Party);
        verification.SubmissionId.ShouldBe(11);
        verification.FamilyName.ShouldBe("Lee");
        verification.DateOfBirth.ShouldBe(Born);
        verification.VerifiedByUserId.ShouldBe(5);
        verification.VerifiedByName.ShouldBe("Alex Adviser");
        verification.RecordedAt.ShouldBe(At);
        verification.Documents.Count.ShouldBe(1);
        verification.IsInForce.ShouldBeTrue();
    }

    [Test]
    public void AParticularThatIsNotFilledIn_IsRefused()
    {
        var noFamilyName = PersonParticulars.Create("Jordan", null, null, Born, null, Today);
        var noDateOfBirth = PersonParticulars.Create("Jordan", null, "Lee", null, null, Today);

        Fields(IdentityVerification.EvidenceRefusalsOf(Party, noFamilyName, [VerifiedParticular.Name],
            VerificationMethod.Other, [])).ShouldBe(["Verifies"]);
        Fields(IdentityVerification.EvidenceRefusalsOf(Party, noDateOfBirth, [VerifiedParticular.DateOfBirth],
            VerificationMethod.Other, [])).ShouldBe(["Verifies"]);
        IdentityVerification.EvidenceRefusalsOf(Party, noDateOfBirth, [VerifiedParticular.Name],
            VerificationMethod.Other, []).ShouldBeEmpty();
    }

    [Test]
    public void Verifies_IsOneOrMoreOfTheNames_WithoutARepeat()
    {
        Fields(Shape([], VerificationMethod.Other, note: "n")).ShouldBe(["Verifies"]);
        Fields(Shape([VerifiedParticular.Name, VerifiedParticular.Name], VerificationMethod.Other, note: "n"))
            .ShouldBe(["Verifies"]);
        Fields(Shape([(VerifiedParticular)7], VerificationMethod.Other, note: "n")).ShouldBe(["Verifies"]);
        Shape(Both, VerificationMethod.Other, note: "n").ShouldBeEmpty();
        Shape(Enum.GetValues<VerifiedParticular>(), VerificationMethod.Other, note: "n").ShouldBeEmpty();
        Shape([VerifiedParticular.Address], VerificationMethod.InPerson, documents: 1).ShouldBeEmpty();
    }

    [TestCase(VerifiedParticular.SourceOfWealth)]
    [TestCase(VerifiedParticular.SourceOfFunds)]
    public void ASource_NeedsANote_WhateverTheMethod(VerifiedParticular source)
    {
        var refusals = Shape([source], VerificationMethod.CertifiedCopy, documents: 1);

        Fields(refusals).ShouldBe(["Note"]);
        refusals[0].Message.ShouldBe("Note is required when a source of wealth or of funds is verified.");
        Shape([source], VerificationMethod.CertifiedCopy, documents: 1, note: "The agreement shows a sale.").ShouldBeEmpty();
    }

    [Test]
    public void TheAddress_CopiesItsLinesAndCountry_AndCoversThemWhileEqual()
    {
        var verification = Record([VerifiedParticular.Address]);

        verification.Verifies.ShouldBe([VerifiedParticular.Address]);
        verification.VerifiesAddress.ShouldBeTrue();
        verification.VerifiedAddress.ShouldBe(Morgan.Address);
        verification.FamilyName.ShouldBeNull();
        verification.SourceOfWealth.ShouldBeNull();
        verification.Covers(VerifiedParticular.Address, Morgan, Sources).ShouldBeTrue();
        verification.MatchesParticulars(Morgan, Sources).ShouldBeTrue();
    }

    [Test]
    public void TheAddress_IsNotCovered_WhenALineOrTheCountryDiffers_OrWhenWithdrawn()
    {
        var verification = Record([VerifiedParticular.Address]);
        var otherLine = MorganAt(["2 Example Street", "Sydney"], "AU");
        var moreLines = MorganAt(["1 Example Street", "Sydney", "NSW 2000"], "AU");
        var otherCountry = MorganAt(["1 Example Street", "Sydney"], "NZ");

        foreach (var now in new[] { otherLine, moreLines, otherCountry })
        {
            verification.Covers(VerifiedParticular.Address, now, Sources).ShouldBeFalse();
            verification.MatchesParticulars(now, Sources).ShouldBeFalse();
        }

        verification.Withdraw(6, At, "Wrong bill.");
        verification.Covers(VerifiedParticular.Address, Morgan, Sources).ShouldBeFalse();
    }

    [Test]
    public void TheSources_CopyTheirTexts_AndAreNotCoveredOnceOneCharacterDiffers()
    {
        var verification = Record([VerifiedParticular.SourceOfWealth, VerifiedParticular.SourceOfFunds], note: "Seen the agreement.");

        verification.Verifies.ShouldBe([VerifiedParticular.SourceOfWealth, VerifiedParticular.SourceOfFunds]);
        verification.SourceOfWealth.ShouldBe(Sources.SourceOfWealth);
        verification.SourceOfFunds.ShouldBe(Sources.SourceOfFunds);
        verification.VerifiedAddress.ShouldBeNull();
        verification.Covers(VerifiedParticular.SourceOfWealth, Morgan, Sources).ShouldBeTrue();
        verification.Covers(VerifiedParticular.SourceOfFunds, Morgan, Sources).ShouldBeTrue();

        var comma = DueDiligenceRelationship.Create(null, Sources.SourceOfFunds, null, null, Sources.SourceOfWealth + ",");
        verification.Covers(VerifiedParticular.SourceOfWealth, Morgan, comma).ShouldBeFalse();
        verification.Covers(VerifiedParticular.SourceOfFunds, Morgan, comma).ShouldBeTrue();
        verification.MatchesParticulars(Morgan, comma).ShouldBeFalse();
    }

    [Test]
    public void SomethingTheRecordDoesNotHold_IsRefusedAtVerifies()
    {
        var noAddress = PersonParticulars.Create("Morgan", null, "Tan", Born, null, Today);
        var noSources = DueDiligenceRelationship.Create("Savings.", null, null, null);

        foreach (var (particulars, relationship, verifies) in new (PersonParticulars, DueDiligenceRelationship, VerifiedParticular)[]
                 {
                     (noAddress, Sources, VerifiedParticular.Address),
                     (Morgan, noSources, VerifiedParticular.SourceOfWealth),
                     (Morgan, noSources, VerifiedParticular.SourceOfFunds)
                 })
        {
            var refusals = IdentityVerification.EvidenceRefusalsOf(
                Party, particulars, [verifies], VerificationMethod.Other, [], relationship);
            Fields(refusals).ShouldBe(["Verifies"]);
            refusals[0].Message.ShouldBe("Verifies names something the record does not hold.");
        }
    }

    [Test]
    public void ASource_OfAPartyThatIsNotTheCustomer_IsRefusedAtVerifies()
    {
        var refusals = IdentityVerification.EvidenceRefusalsOf(
            Party, Morgan, [VerifiedParticular.SourceOfFunds], VerificationMethod.Other, [], relationship: null);

        Fields(refusals).ShouldBe(["Verifies"]);
        refusals[0].Message.ShouldBe("SourceOfWealth and SourceOfFunds are verified on the customer party.");
        IdentityVerification.EvidenceRefusalsOf(Party, Morgan, [VerifiedParticular.Address], VerificationMethod.Other, [], null)
            .ShouldBeEmpty();
    }

    [Test]
    public void Record_RefusesASourceWithoutANote()
    {
        Should.Throw<DomainException>(() => Record([VerifiedParticular.SourceOfWealth], method: VerificationMethod.InPerson, note: null))
            .Message.ShouldBe("Note is required when a source of wealth or of funds is verified.");
    }

    [Test]
    public void InPersonAndCertifiedCopy_NeedADocument()
    {
        Fields(Shape(Both, VerificationMethod.InPerson)).ShouldBe(["Documents"]);
        Fields(Shape(Both, VerificationMethod.CertifiedCopy)).ShouldBe(["Documents"]);
        Shape(Both, VerificationMethod.InPerson, documents: 1).ShouldBeEmpty();
        Fields(Shape(Both, VerificationMethod.InPerson, documents: 6)).ShouldBe(["Documents"]);
        Shape(Both, VerificationMethod.InPerson, documents: 5).ShouldBeEmpty();
    }

    [Test]
    public void CertifiedCopy_NeedsACertifiedDocument()
    {
        Fields(IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.CertifiedCopy, [Passport()]))
            .ShouldBe(["Documents"]);
        IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.CertifiedCopy,
            [Passport(), Passport(certified: true)]).ShouldBeEmpty();
    }

    [Test]
    public void ADocumentThatIsMissingRemovedOfAnotherPartyOrRepeated_IsRefused()
    {
        var removed = Passport();
        removed.Remove(inEvidence: false, 5, At);
        var passport = Passport();

        foreach (var documents in new IReadOnlyList<IdentityDocument?>[]
                 {
                     [null], [removed], [Passport(party: Party + 1)], [passport, passport]
                 })
        {
            Fields(IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.InPerson, documents))
                .ShouldBe(["Documents"]);
        }
    }

    [Test]
    public void Electronic_NeedsASource_AndTakesAReference()
    {
        Fields(Shape(Both, VerificationMethod.Electronic)).ShouldBe(["Source"]);
        Shape(Both, VerificationMethod.Electronic, source: "Example Identity Service", reference: "CHK-0000123").ShouldBeEmpty();
        Fields(Shape(Both, VerificationMethod.Electronic, source: new string('s', 201), reference: new string('r', 101)))
            .ShouldBe(["Source", "SourceReference"]);
    }

    [Test]
    public void AnotherMethod_RefusesASourceAndAReference()
    {
        Fields(Shape(Both, VerificationMethod.InPerson, documents: 1, source: "S", reference: "R"))
            .ShouldBe(["Source", "SourceReference"]);
    }

    [Test]
    public void Other_NeedsANote_AndANoteIsAtMost1000Characters()
    {
        Fields(Shape(Both, VerificationMethod.Other)).ShouldBe(["Note"]);
        Shape(Both, VerificationMethod.Other, note: new string('n', 1000)).ShouldBeEmpty();
        Fields(Shape(Both, VerificationMethod.InPerson, documents: 1, note: new string('n', 1001))).ShouldBe(["Note"]);
        Shape(Both, VerificationMethod.InPerson, documents: 1, note: "Seen at the office.").ShouldBeEmpty();
    }

    [Test]
    public void VerifiedOn_AtEachBound()
    {
        Shape(Both, VerificationMethod.Other, note: "n", verifiedOn: new DateOnly(1900, 1, 1)).ShouldBeEmpty();
        Shape(Both, VerificationMethod.Other, note: "n", verifiedOn: Today.AddDays(1)).ShouldBeEmpty();
        Fields(Shape(Both, VerificationMethod.Other, note: "n", verifiedOn: Today.AddDays(2))).ShouldBe(["VerifiedOn"]);
        Fields(Shape(Both, VerificationMethod.Other, note: "n", verifiedOn: new DateOnly(1899, 12, 31))).ShouldBe(["VerifiedOn"]);
        Fields(IdentityVerification.ShapeRefusalsOf(Both, VerificationMethod.Other, 0, null, null, "n", null, Today))
            .ShouldBe(["VerifiedOn"]);
    }

    [Test]
    public void Withdraw_Once_KeepsWhoWhenAndWhy_AndTwice_IsRefused()
    {
        var verification = Verify(Both);

        verification.Withdraw(6, At.AddDays(1), "  Recorded for the wrong Customer.  ");

        verification.IsInForce.ShouldBeFalse();
        verification.WithdrawnByUserId.ShouldBe(6);
        verification.WithdrawnAt.ShouldBe(At.AddDays(1));
        verification.WithdrawalReason.ShouldBe("Recorded for the wrong Customer.");
        Should.Throw<DomainException>(() => verification.Withdraw(6, At.AddDays(2), "Again"))
            .Message.ShouldBe("The verification is already withdrawn.");
    }

    [Test]
    public void Withdraw_NeedsAReason()
    {
        Should.Throw<DomainException>(() => Verify(Both).Withdraw(6, At, " "));
        Should.Throw<DomainException>(() => Verify(Both).Withdraw(6, At, new string('r', 1001)));
    }

    [Test]
    public void Covers_WhenTheNameIsEqual()
    {
        var verification = Verify(Both);

        verification.Covers(VerifiedParticular.Name, Jordan).ShouldBeTrue();
        verification.Covers(VerifiedParticular.DateOfBirth, Jordan).ShouldBeTrue();
        verification.MatchesParticulars(Jordan).ShouldBeTrue();
        IdentityVerification.Unverified([verification], Jordan).ShouldBeEmpty();
    }

    [Test]
    public void DoesNotCover_ANameThatDiffersInOneField_OrInCase()
    {
        var verification = Verify(Both);
        var married = PersonParticulars.Create("Jordan", "Mere", "Lee-Tane", Born, null, Today);
        var lowerCase = PersonParticulars.Create("Jordan", "mere", "Lee", Born, null, Today);
        var noMiddleName = PersonParticulars.Create("Jordan", null, "Lee", Born, null, Today);

        foreach (var now in new[] { married, lowerCase, noMiddleName })
        {
            verification.Covers(VerifiedParticular.Name, now).ShouldBeFalse();
            verification.Covers(VerifiedParticular.DateOfBirth, now).ShouldBeTrue();
            verification.MatchesParticulars(now).ShouldBeFalse();
            IdentityVerification.Unverified([verification], now).ShouldBe([VerifiedParticular.Name]);
        }
    }

    [Test]
    public void AWithdrawnVerification_CoversNothing_ButStillMatches()
    {
        var verification = Verify(Both);
        verification.Withdraw(6, At, "Wrong person.");

        verification.Covers(VerifiedParticular.Name, Jordan).ShouldBeFalse();
        verification.MatchesParticulars(Jordan).ShouldBeTrue();
        IdentityVerification.Unverified([verification], Jordan).ShouldBe(Both);
    }

    [Test]
    public void AOneNamePerson_IsCovered_WithTheMissingFieldsEqual()
    {
        var sukarno = PersonParticulars.Create(null, null, "Sukarno", Born, null, Today);
        var verification = IdentityVerification.Record(
            7, Party, 11, sukarno, [VerifiedParticular.Name], VerificationMethod.Other, [], Today, null, null, "Seen.",
            5, "Alex Adviser", At);

        verification.Covers(VerifiedParticular.Name, sukarno).ShouldBeTrue();
        IdentityVerification.Unverified([verification], sukarno).ShouldBe([VerifiedParticular.DateOfBirth]);
    }

    [Test]
    public void NoVerification_LeavesBothUnverified()
    {
        IdentityVerification.Unverified([], Jordan).ShouldBe(Both);
        IdentityVerification.Unverified([], PersonParticulars.Empty).ShouldBe(Both);
    }

    private static readonly PersonParticulars Morgan = MorganAt(["1 Example Street", "Sydney"], "AU");

    private static readonly DueDiligenceRelationship Sources = DueDiligenceRelationship.Create(
        "Investing the proceeds of a sale.",
        "Proceeds of the sale of Tan Freight Pty Ltd in March 2026.",
        null,
        null,
        "Founded and ran a freight business for twenty years and sold it in 2026.");

    private static PersonParticulars MorganAt(IReadOnlyList<string> lines, string country) =>
        PersonParticulars.Create("Morgan", null, "Tan", Born, Address.Create(lines.Cast<string?>().ToList(), country), Today);

    private static IdentityVerification Record(
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method = VerificationMethod.Other,
        string? note = "Bill received by email.") =>
        IdentityVerification.Record(
            7, Party, 11, Morgan, verifies, method, [Passport()], Today, null, null, note, 5, "Alex Adviser", At,
            relationship: Sources);

    [Test]
    public void Electronic_WithAnIdentityCheckAndNoSource_HasTheShape_AndWithNeither_IsRefusedAtSource()
    {
        Shape(Both, VerificationMethod.Electronic, checks: 1).ShouldBeEmpty();
        Shape(Both, VerificationMethod.Electronic, source: "Example Identity Service").ShouldBeEmpty();
        Shape(Both, VerificationMethod.Electronic, checks: 1, source: "Example Identity Service", reference: "CHK-1").ShouldBeEmpty();
        Shape(Both, VerificationMethod.Electronic).ShouldBe([new DueDiligenceRefusal("Source", IdentityVerification.CheckOrSourceMessage)]);
    }

    [Test]
    public void AnIdentityCheck_IsTakenByEachMethod()
    {
        Shape(Both, VerificationMethod.InPerson, documents: 1, checks: 1).ShouldBeEmpty();
        Shape(Both, VerificationMethod.CertifiedCopy, documents: 1, checks: 1).ShouldBeEmpty();
        Shape(Both, VerificationMethod.Electronic, checks: 1).ShouldBeEmpty();
        Shape(Both, VerificationMethod.Other, checks: 1, note: "Checked against a register.").ShouldBeEmpty();
    }

    [Test]
    public void AnIdentityCheck_OnAVerificationOfTheAddressAlone_IsRefused_AndSixAreRefused()
    {
        Shape([VerifiedParticular.Address], VerificationMethod.Electronic, checks: 1)
            .ShouldBe([new DueDiligenceRefusal("IdentityChecks", IdentityVerification.IdentityChecksVerifiesMessage)]);
        Shape([VerifiedParticular.DateOfBirth], VerificationMethod.Electronic, checks: 5).ShouldBeEmpty();
        Shape(Both, VerificationMethod.Electronic, checks: 6)
            .ShouldBe([new DueDiligenceRefusal("IdentityChecks", IdentityVerification.IdentityChecksMessage)]);
    }

    [Test]
    public void AVerification_RestsOnAnAnsweredCheckOfItsParty_OfTheParticulars()
    {
        var check = Answered(Check());

        IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.Electronic, [], identityChecks: [check])
            .ShouldBeEmpty();
        var verification = IdentityVerification.Record(
            7, Party, 11, Jordan, Both, VerificationMethod.Electronic, [], Today, null, null, null, 5, "Alex Adviser", At,
            identityChecks: [check]);

        verification.IdentityChecks.Select(row => (row.IdentityCheckId, row.TenantId)).ShouldBe([(check.Id, 7)]);
        verification.Source.ShouldBeNull();
    }

    private static IEnumerable<TestCaseData> ChecksThatCannotBeNamed()
    {
        yield return new TestCaseData(null).SetName("AMissingCheck_IsRefused");
        yield return new TestCaseData(Answered(Check(party: 4))).SetName("ACheckOfAnotherParty_IsRefused");
        yield return new TestCaseData(Check()).SetName("APendingCheck_IsRefused");
        yield return new TestCaseData(Cancelled(Check())).SetName("ACancelledCheck_IsRefused");
        yield return new TestCaseData(Answered(Check(PersonParticulars.Create("Jordan", null, "Lee", Born, null, Today))))
            .SetName("ACheckOfOtherParticulars_IsRefused");
    }

    [TestCaseSource(nameof(ChecksThatCannotBeNamed))]
    public void ACheckThatIsNotAnAnsweredCheckOfThePartysParticulars_IsRefusedAtIdentityChecks(DueDiligenceIdentityCheck? check)
    {
        IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.Electronic, [], identityChecks: [check])
            .ShouldBe([new DueDiligenceRefusal("IdentityChecks", IdentityVerification.IdentityChecksMessage)]);
        if (check is not null)
        {
            Should.Throw<DomainException>(() => IdentityVerification.Record(
                7, Party, 11, Jordan, Both, VerificationMethod.Electronic, [], Today, null, null, null, 5, "Alex Adviser", At,
                identityChecks: [check]));
        }
    }

    [Test]
    public void ACheckWhoseResultsDidNotMatch_MayBeNamed()
    {
        var check = Check();
        check.Answer("IC1", [new IdentityCheckFinding(
            "Sample credit file", IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.NotChecked, null)], At);

        IdentityVerification.EvidenceRefusalsOf(Party, Jordan, Both, VerificationMethod.Electronic, [], identityChecks: [check])
            .ShouldBeEmpty();
    }

    private static DueDiligenceIdentityCheck Check(PersonParticulars? particulars = null, int party = Party) =>
        DueDiligenceIdentityCheck.Ask(
            7, 2, party, 11, particulars ?? Jordan, null, new IdentityCheckConsent(Today, "Signed form."), "simulator", "NZ",
            new DueDiligenceActor(5, "Alex Adviser"), At);

    private static DueDiligenceIdentityCheck Answered(DueDiligenceIdentityCheck check)
    {
        check.Answer("IC1", [], At);
        return check;
    }

    private static DueDiligenceIdentityCheck Cancelled(DueDiligenceIdentityCheck check)
    {
        check.Cancel(new DueDiligenceActor(5, "Alex Adviser"), At);
        return check;
    }

    private static IdentityVerification Verify(IReadOnlyList<VerifiedParticular> verifies) =>
        IdentityVerification.Record(
            7, Party, 11, Jordan, verifies, VerificationMethod.InPerson, [Passport()], Today, null, null, null, 5,
            "Alex Adviser", At);

    private static IdentityDocument Passport(int party = Party, bool certified = false) =>
        IdentityDocument.Record(
            7, party, IdentityDocumentType.Passport, null, "NZ", "LM654321", null, new DateOnly(2032, 5, 4),
            certified ? DocumentCertification.Create("Alex Referee", "Justice of the peace", Today, Today) : null, 5, At);

    private static IReadOnlyList<DueDiligenceRefusal> Shape(
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method,
        int documents = 0,
        string? source = null,
        string? reference = null,
        string? note = null,
        DateOnly? verifiedOn = null,
        int checks = 0) =>
        IdentityVerification.ShapeRefusalsOf(verifies, method, documents, source, reference, note, verifiedOn ?? Today, Today, checks);

    private static string[] Fields(IReadOnlyList<DueDiligenceRefusal> refusals) =>
        refusals.Select(refusal => refusal.Field).ToArray();
}
