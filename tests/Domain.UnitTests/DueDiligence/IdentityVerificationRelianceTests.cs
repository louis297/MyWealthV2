using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-reliance R13 to R20: a verification by reliance, the arrangement it names, the firm name it
/// keeps, what it covers, and its verification records.</summary>
public class IdentityVerificationRelianceTests
{
    private const int Party = 3;
    private static readonly DateOnly Today = new(2027, 3, 2);
    private static readonly DateTimeOffset At = new(2027, 3, 2, 1, 33, 0, TimeSpan.Zero);
    private static readonly DateOnly Born = new(1990, 8, 12);

    private static readonly PersonParticulars Robin =
        PersonParticulars.Create("Robin", null, "Tane", Born, null, Today);

    private static readonly VerifiedParticular[] Both = [VerifiedParticular.Name, VerifiedParticular.DateOfBirth];

    private static RelianceArrangement Arrangement(RelianceDirection direction = RelianceDirection.Inward) =>
        RelianceArrangement.Create(
            7, direction, RelianceBasis.ReportingEntity, "Kauri Wealth Limited", "NZ", null, new DateOnly(2027, 3, 1),
            direction == RelianceDirection.Inward ? "Kauri keeps records." : null, 5, "Morgan Reid", At);

    private static IdentityVerification ByReliance(RelianceArrangement arrangement, string? sourceReference = "KW-004417") =>
        IdentityVerification.Record(
            7, Party, 11, Robin, Both, VerificationMethod.Reliance, [], Today, null, sourceReference, null, 9,
            "Alex Adviser", At, arrangement: arrangement);

    private static string[] Fields(IEnumerable<DueDiligenceRefusal> refusals) =>
        refusals.Select(refusal => refusal.Field).ToArray();

    private static string[] Shape(
        VerificationMethod method,
        bool namesArrangement,
        IReadOnlyList<VerifiedParticular>? verifies = null,
        string? source = null,
        string? sourceReference = null,
        string? note = null) =>
        Fields(IdentityVerification.ShapeRefusalsOf(
            verifies ?? Both, method, 0, source, sourceReference, note, Today, Today, namesArrangement: namesArrangement));

    [Test]
    public void AVerificationByReliance_KeepsTheArrangementAndItsFirmName_AndNeedsNoDocument()
    {
        var verification = ByReliance(Arrangement());

        verification.Method.ShouldBe(VerificationMethod.Reliance);
        verification.RelianceArrangementId.ShouldBe(0);
        verification.RelianceFirmName.ShouldBe("Kauri Wealth Limited");
        verification.SourceReference.ShouldBe("KW-004417");
        verification.Documents.ShouldBeEmpty();
        verification.FamilyName.ShouldBe("Tane");
        verification.DateOfBirth.ShouldBe(Born);
    }

    [Test]
    public void TheFirmName_IsTheOneAtTheWrite_AfterTheArrangementIsRenamed()
    {
        var arrangement = Arrangement();
        var verification = ByReliance(arrangement);

        arrangement.Change("Kauri Wealth (in liquidation)", "NZ", null, new DateOnly(2027, 3, 1), "Renamed.", Today);

        verification.RelianceFirmName.ShouldBe("Kauri Wealth Limited");
    }

    [Test]
    public void AnInwardArrangementInForce_IsTaken()
    {
        IdentityVerification.RelianceRefusalsOf(VerificationMethod.Reliance, Arrangement()).ShouldBeEmpty();
    }

    [Test]
    public void NoArrangementFound_AnOutwardOne_AndAnEndedOne_AreRefused()
    {
        var ended = Arrangement();
        ended.End(Today, 5, "Morgan Reid", At, "Gone.");

        foreach (var arrangement in new[] { null, Arrangement(RelianceDirection.Outward), ended })
        {
            IdentityVerification.RelianceRefusalsOf(VerificationMethod.Reliance, arrangement).ShouldHaveSingleItem()
                .ShouldBe(new("RelianceArrangement", IdentityVerification.RelianceArrangementMessage));
            Should.Throw<DomainException>(() => ByReliance(arrangement!))
                .Message.ShouldBe(IdentityVerification.RelianceArrangementMessage);
        }
    }

    [Test]
    public void AnotherMethod_NeedsNoArrangement()
    {
        IdentityVerification.RelianceRefusalsOf(VerificationMethod.InPerson, null).ShouldBeEmpty();
    }

    [Test]
    public void TheMethodReliance_WithoutAnArrangement_AndAnotherMethodWithOne_AreRefusedAtTheArrangement()
    {
        IdentityVerification.ShapeRefusalsOf(Both, VerificationMethod.Reliance, 0, null, null, null, Today, Today)
            .ShouldHaveSingleItem()
            .ShouldBe(new("RelianceArrangement", IdentityVerification.RelianceArrangementNeededMessage));
        IdentityVerification.ShapeRefusalsOf(
                Both, VerificationMethod.Other, 0, null, null, "An exception.", Today, Today, namesArrangement: true)
            .ShouldHaveSingleItem()
            .ShouldBe(new("RelianceArrangement", IdentityVerification.RelianceArrangementRefusedMessage));
    }

    [Test]
    public void AReference_IsTaken_AndASource_IsRefused()
    {
        Shape(VerificationMethod.Reliance, true, sourceReference: "KW-004417").ShouldBeEmpty();
        Shape(VerificationMethod.Reliance, true, sourceReference: new string('r', 101)).ShouldBe(["SourceReference"]);
        Shape(VerificationMethod.Reliance, true, source: "Kauri").ShouldBe(["Source"]);
        Shape(VerificationMethod.InPerson, false, sourceReference: "KW-004417").ShouldContain("SourceReference");
    }

    [Test]
    public void ALink_IsRefused()
    {
        VerificationLink.RefusalsOf(VerificationMethod.Reliance, new LinkStatement(LinkMechanism.Other, "A link.", null), Today)
            .ShouldNotBeEmpty();
    }

    [Test]
    public void EveryNameOfVerifies_IsTaken([Values] VerifiedParticular particular)
    {
        var note = particular is VerifiedParticular.SourceOfWealth or VerifiedParticular.SourceOfFunds
            or VerifiedParticular.Structure
            ? "Kauri sent its statement."
            : null;

        Shape(VerificationMethod.Reliance, true, [particular], note: note).ShouldBeEmpty();
    }

    [Test]
    public void AVerificationByReliance_CoversAsAnyOther_AlsoAfterItsArrangementEnds()
    {
        var arrangement = Arrangement();
        var verification = ByReliance(arrangement);

        arrangement.End(Today, 5, "Morgan Reid", At, "Gone.");

        verification.Covers(VerifiedParticular.Name, Robin).ShouldBeTrue();
        verification.Covers(VerifiedParticular.DateOfBirth, Robin).ShouldBeTrue();
        IdentityVerification.Unverified([verification], Robin, Both).ShouldBeEmpty();
    }

    [Test]
    public void AVerificationOfAnotherMethod_KeepsNoArrangement()
    {
        var verification = IdentityVerification.Record(
            7, Party, 11, Robin, Both, VerificationMethod.Other, [], Today, null, null, "An exception.", 9,
            "Alex Adviser", At);

        verification.RelianceArrangementId.ShouldBeNull();
        verification.RelianceFirmName.ShouldBeNull();
    }

    private static readonly DueDiligenceActor Alex = new(9, "Alex Adviser");

    private static IdentityDocument Document(int id, int party = Party)
    {
        var document = IdentityDocument.Record(
            7, party, IdentityDocumentType.Passport, null, "NZ", $"LM65432{id}", null, new DateOnly(2032, 5, 4), null, 5, At);
        document.Id = id;
        return document;
    }

    private static string[] Fields(IReadOnlyList<DueDiligenceRefusal> refusals, string? message = null)
    {
        if (message is not null)
        {
            refusals.ShouldAllBe(refusal => refusal.Message == message);
        }

        return refusals.Select(refusal => refusal.Field).ToArray();
    }

    [Test]
    public void TheRecords_StartNotRequested_AndAnotherMethodHasNone()
    {
        ByReliance(Arrangement()).RecordsState.ShouldBe(RelianceRecordsState.NotRequested);
        IdentityVerification.Record(
                7, Party, 11, Robin, Both, VerificationMethod.Other, [], Today, null, null, "An exception.", 9,
                "Alex Adviser", At)
            .RecordsState.ShouldBeNull();
    }

    [Test]
    public void ARequest_KeepsTheDayWhoAndWhen_AndTheRecordsAreRequested()
    {
        var verification = ByReliance(Arrangement());

        verification.RequestRecords(Today.AddDays(8), Alex, At.AddDays(8));

        verification.RecordsState.ShouldBe(RelianceRecordsState.Requested);
        verification.RecordsRequestedOn.ShouldBe(Today.AddDays(8));
        verification.RecordsRequestedByUserId.ShouldBe(9);
        verification.RecordsRequestedByName.ShouldBe("Alex Adviser");
        verification.RecordsRequestedAt.ShouldBe(At.AddDays(8));
    }

    [Test]
    public void ARequestTwice_ARequestAfterAReceipt_AndADayOutOfItsRange_AreRefused()
    {
        var verification = ByReliance(Arrangement());
        Fields(verification.RequestRecordsRefusalsOf(Today.AddDays(2), Today)).ShouldBe(["RequestedOn"]);
        Fields(verification.RequestRecordsRefusalsOf(null, Today)).ShouldBe(["RequestedOn"]);
        verification.RequestRecords(Today, Alex, At);

        Fields(verification.RequestRecordsRefusalsOf(Today, Today), IdentityVerification.RecordsRequestedMessage).ShouldBe(["Records"]);
        Should.Throw<DomainException>(() => verification.RequestRecords(Today, Alex, At));
        verification.ReceiveRecords(Today, [], "Kauri sent its file.", Alex, At);
        Fields(verification.RequestRecordsRefusalsOf(Today, Today), IdentityVerification.RecordsRequestedMessage).ShouldBe(["Records"]);
    }

    [Test]
    public void ARequestOrAReceipt_OnAnotherMethod_OrOnAWithdrawnVerification_IsRefused()
    {
        var other = IdentityVerification.Record(
            7, Party, 11, Robin, Both, VerificationMethod.Other, [], Today, null, null, "An exception.", 9, "Alex Adviser", At);
        var withdrawn = ByReliance(Arrangement());
        withdrawn.Withdraw(9, At, "Wrong person.");

        Fields(other.RequestRecordsRefusalsOf(Today, Today), IdentityVerification.RecordsMethodMessage).ShouldBe(["Records"]);
        Fields(other.ReceiveRecordsRefusalsOf(Today, [], "Came.", Today), IdentityVerification.RecordsMethodMessage).ShouldBe(["Records"]);
        Fields(withdrawn.RequestRecordsRefusalsOf(Today, Today), IdentityVerification.RecordsWithdrawnMessage).ShouldBe(["Records"]);
        Fields(withdrawn.ReceiveRecordsRefusalsOf(Today, [], "Came.", Today), IdentityVerification.RecordsWithdrawnMessage).ShouldBe(["Records"]);
    }

    [Test]
    public void AReceipt_WithoutARequest_AddsTheDocuments_MarkedAsComeWithTheRecords()
    {
        var passport = Document(41);
        var verification = IdentityVerification.Record(
            7, Party, 11, Robin, Both, VerificationMethod.Reliance, [passport], Today, null, null, null, 9,
            "Alex Adviser", At, arrangement: Arrangement());
        var scan = Document(42);

        verification.ReceiveRecords(Today.AddDays(10), [scan], " The passport Kauri saw. ", Alex, At.AddDays(10));

        verification.RecordsState.ShouldBe(RelianceRecordsState.Received);
        verification.RecordsRequestedOn.ShouldBeNull();
        verification.RecordsReceivedOn.ShouldBe(Today.AddDays(10));
        verification.RecordsReceivedByUserId.ShouldBe(9);
        verification.RecordsReceivedByName.ShouldBe("Alex Adviser");
        verification.RecordsReceivedAt.ShouldBe(At.AddDays(10));
        verification.RecordsNote.ShouldBe("The passport Kauri saw.");
        verification.Documents.Select(document => (document.DocumentId, document.WithRecords)).ShouldBe([(41, false), (42, true)]);
    }

    [Test]
    public void AReceiptAfterARequest_IsTaken_AndOneBeforeIt_IsRefused()
    {
        var verification = ByReliance(Arrangement());
        verification.RequestRecords(Today, Alex, At);

        Fields(verification.ReceiveRecordsRefusalsOf(Today.AddDays(-1), [], "Came.", Today)).ShouldBe(["ReceivedOn"]);
        Fields(verification.ReceiveRecordsRefusalsOf(Today.AddDays(2), [], "Came.", Today)).ShouldBe(["ReceivedOn"]);
        Fields(verification.ReceiveRecordsRefusalsOf(null, [], "Came.", Today)).ShouldBe(["ReceivedOn"]);
        verification.ReceiveRecordsRefusalsOf(Today, [], "Came.", Today).ShouldBeEmpty();
    }

    [Test]
    public void AReceiptTwice_IsRefused()
    {
        var verification = ByReliance(Arrangement());
        verification.ReceiveRecords(Today, [], "Came.", Alex, At);

        Fields(verification.ReceiveRecordsRefusalsOf(Today, [], "Again.", Today), IdentityVerification.RecordsReceivedMessage)
            .ShouldBe(["Records"]);
        Should.Throw<DomainException>(() => verification.ReceiveRecords(Today, [], "Again.", Alex, At));
    }

    [Test]
    public void AReceiptWithNoDocument_NeedsANote_AndANoteHasALimit()
    {
        var verification = ByReliance(Arrangement());

        Fields(verification.ReceiveRecordsRefusalsOf(Today, [], null, Today), IdentityVerification.RecordsNoteNeededMessage)
            .ShouldBe(["Note"]);
        Fields(verification.ReceiveRecordsRefusalsOf(Today, [], "  ", Today)).ShouldBe(["Note"]);
        verification.ReceiveRecordsRefusalsOf(Today, [Document(42)], null, Today).ShouldBeEmpty();
        verification.ReceiveRecordsRefusalsOf(Today, [Document(42)], new string('n', 1000), Today).ShouldBeEmpty();
        Fields(verification.ReceiveRecordsRefusalsOf(Today, [Document(42)], new string('n', 1001), Today)).ShouldBe(["Note"]);
    }

    [Test]
    public void ADocumentOfAnotherParty_ARemovedOne_AMissingOne_ARepeat_OneItRestsOnAlready_AndASixth_AreRefused()
    {
        var passport = Document(41);
        var verification = IdentityVerification.Record(
            7, Party, 11, Robin, Both, VerificationMethod.Reliance, [passport], Today, null, null, null, 9,
            "Alex Adviser", At, arrangement: Arrangement());
        var removed = Document(43);
        removed.Remove(false, 9, At);
        var scan = Document(42);

        foreach (var documents in new IReadOnlyList<IdentityDocument?>[]
                 {
                     [Document(44, party: 99)], [removed], [null], [scan, scan], [passport],
                     [Document(51), Document(52), Document(53), Document(54), Document(55), Document(56)]
                 })
        {
            Fields(verification.ReceiveRecordsRefusalsOf(Today, documents, null, Today), IdentityVerification.RecordsDocumentsMessage)
                .ShouldBe(["Documents"]);
        }
    }

    [Test]
    public void ARequestAReceiptAndAnEnd_ChangeNoCover()
    {
        var arrangement = Arrangement();
        var verification = ByReliance(arrangement);

        verification.RequestRecords(Today, Alex, At);
        verification.ReceiveRecords(Today, [Document(42)], null, Alex, At);
        arrangement.End(Today, 5, "Morgan Reid", At, "Gone.");

        verification.IsInForce.ShouldBeTrue();
        IdentityVerification.Unverified([verification], Robin, Both).ShouldBeEmpty();
    }
}
