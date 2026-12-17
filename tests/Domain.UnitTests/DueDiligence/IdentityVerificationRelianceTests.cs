using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-reliance R13 to R16: a verification by reliance, the arrangement it names, the firm name it
/// keeps, and what it covers.</summary>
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
}
