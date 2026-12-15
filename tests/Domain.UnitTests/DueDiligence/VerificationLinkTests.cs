using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R27, R28: the link of an electronic verification, open or complete.</summary>
public class VerificationLinkTests
{
    private const int Party = 3;
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 2, 30, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    private static readonly PersonParticulars Casey =
        PersonParticulars.Create("Casey", null, "Ngata", new DateOnly(1992, 11, 3), null, Today);

    private static IReadOnlyList<DueDiligenceRefusal> Refusals(VerificationMethod method, LinkStatement? link) =>
        VerificationLink.RefusalsOf(method, link, Today);

    private static DueDiligenceRefusal Link(string message) => new("Link", message);

    private static IdentityVerification Verify(LinkStatement? link, VerificationMethod method = VerificationMethod.Electronic) =>
        IdentityVerification.Record(
            7, Party, 11, Casey, [VerifiedParticular.Name, VerifiedParticular.DateOfBirth], method, [], Today,
            method == VerificationMethod.Electronic ? "Sample identity service" : null, null,
            method == VerificationMethod.Other ? "Checked." : null, 5, "Alex Adviser", At,
            link: link);

    [TestCase(VerificationMethod.InPerson)]
    [TestCase(VerificationMethod.CertifiedCopy)]
    [TestCase(VerificationMethod.Other)]
    public void ALink_OnAVerificationThatIsNotElectronic_IsRefused(VerificationMethod method)
    {
        Refusals(method, new LinkStatement(LinkMechanism.InPersonVisit, null, null))
            .ShouldBe([Link(VerificationLink.OnlyElectronicMessage)]);
        Refusals(method, null).ShouldBeEmpty();
    }

    [TestCase(LinkMechanism.Biometric)]
    [TestCase(LinkMechanism.FirstPayment)]
    [TestCase(LinkMechanism.InPersonVisit)]
    public void AMechanismOtherThanOther_NeedsNoNote_AndMayHaveOne(LinkMechanism mechanism)
    {
        Refusals(VerificationMethod.Electronic, new LinkStatement(mechanism, null, null)).ShouldBeEmpty();
        Refusals(VerificationMethod.Electronic, new LinkStatement(mechanism, "Told on the phone.", null)).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Other_WithoutANote_IsRefused(string? note)
    {
        Refusals(VerificationMethod.Electronic, new LinkStatement(LinkMechanism.Other, note, null))
            .ShouldBe([Link(VerificationLink.OtherNoteMessage)]);
        Refusals(VerificationMethod.Electronic, new LinkStatement(LinkMechanism.Other, "A video call with the passport.", null))
            .ShouldBeEmpty();
    }

    [TestCase(LinkMechanism.Biometric)]
    [TestCase(LinkMechanism.InPersonVisit)]
    [TestCase(LinkMechanism.Other)]
    public void ADay_AtEachBound_IsTaken_ByAMechanismOtherThanFirstPayment(LinkMechanism mechanism)
    {
        Refusals(VerificationMethod.Electronic, new LinkStatement(mechanism, "Note.", new DateOnly(1900, 1, 1))).ShouldBeEmpty();
        Refusals(VerificationMethod.Electronic, new LinkStatement(mechanism, "Note.", Today.AddDays(1))).ShouldBeEmpty();
    }

    [Test]
    public void FirstPayment_WithADayAtTheWrite_IsRefused()
    {
        Refusals(VerificationMethod.Electronic, new LinkStatement(LinkMechanism.FirstPayment, null, Today))
            .ShouldBe([Link(VerificationLink.FirstPaymentOpenMessage)]);
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData(new LinkStatement((LinkMechanism)9, null, null)).SetName("AnUnknownMechanism_IsRefused");
        yield return new TestCaseData(new LinkStatement(LinkMechanism.Biometric, new string('n', 1001), null)).SetName("ANoteOver1000_IsRefused");
        yield return new TestCaseData(new LinkStatement(LinkMechanism.Biometric, null, new DateOnly(1899, 12, 31))).SetName("ADayBefore1900_IsRefused");
        yield return new TestCaseData(new LinkStatement(LinkMechanism.Biometric, null, Today.AddDays(2))).SetName("ADayTwoDaysAhead_IsRefused");
    }

    [TestCaseSource(nameof(WrongShapes))]
    public void AWrongShape_IsRefused(LinkStatement link)
    {
        Refusals(VerificationMethod.Electronic, link).ShouldBe([Link(VerificationLink.ShapeMessage)]);
    }

    [Test]
    public void AnOpenLink_IsKeptWithItsTrimmedNote_AndIsOpen()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.FirstPayment, "  From their own account.  ", null));

        verification.Link.ShouldBe(new VerificationLink(LinkMechanism.FirstPayment, "From their own account.", null));
        verification.Link!.IsOpen.ShouldBeTrue();
    }

    [Test]
    public void ALinkCompleteAtTheWrite_KeepsTheVerifierAndTheTimeOfTheWrite()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.Biometric, null, Today));

        verification.Link.ShouldBe(new VerificationLink(
            LinkMechanism.Biometric, null, new LinkCompletion(Today, 5, "Alex Adviser", At, null, null)));
        verification.Link!.IsOpen.ShouldBeFalse();
    }

    [Test]
    public void AVerificationWithNoLink_HasNone_AndALinkThatIsRefused_RecordsNothing()
    {
        Verify(null).Link.ShouldBeNull();
        Verify(null, VerificationMethod.Other).Link.ShouldBeNull();
        Should.Throw<DomainException>(() => Verify(new LinkStatement(LinkMechanism.Biometric, null, null), VerificationMethod.Other))
            .Message.ShouldBe(VerificationLink.OnlyElectronicMessage);
    }

    [Test]
    public void ACompletion_KeepsTheDayWhoWhenAndTheNote_AndASecondIsRefused()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.InPersonVisit, null, null));

        verification.CompleteLink(Today, "  Saw the passport.  ", null, Taylor, At.AddDays(1));

        verification.Link!.Completed.ShouldBe(new LinkCompletion(Today, 8, "Taylor Admin", At.AddDays(1), "Saw the passport.", null));
        verification.CompletionRefusalsOf(Today, null, false, Today).ShouldBe([Link(VerificationLink.NoOpenLinkMessage)]);
        Should.Throw<DomainException>(() => verification.CompleteLink(Today, null, null, Taylor, At))
            .Message.ShouldBe(VerificationLink.NoOpenLinkMessage);
    }

    [Test]
    public void ACompletion_OfAWithdrawnVerification_OrOneWithNoLink_IsRefused()
    {
        var withdrawn = Verify(new LinkStatement(LinkMechanism.InPersonVisit, null, null));
        withdrawn.Withdraw(5, At, "Recorded for the wrong Customer.");

        withdrawn.CompletionRefusalsOf(Today, null, false, Today).ShouldBe([Link(VerificationLink.NoOpenLinkMessage)]);
        Verify(null).CompletionRefusalsOf(Today, null, false, Today).ShouldBe([Link(VerificationLink.NoOpenLinkMessage)]);
        Should.Throw<DomainException>(() => withdrawn.CompleteLink(Today, null, null, Taylor, At));
    }

    [Test]
    public void ACompletion_WithADayOutOfRange_OrANoteOver1000_IsRefused()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.InPersonVisit, null, null));

        verification.CompletionRefusalsOf(Today.AddDays(2), null, false, Today).ShouldBe([Link(VerificationLink.CompletedOnMessage)]);
        verification.CompletionRefusalsOf(Today, new string('n', 1001), false, Today)
            .ShouldBe([new DueDiligenceRefusal("Note", VerificationLink.NoteMessage)]);
        verification.Link!.IsOpen.ShouldBeTrue();
    }

    [Test]
    public void AFirstPayment_CompletedWithAReceipt_KeepsTheCopyOfIt()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.FirstPayment, null, null));
        var receipt = new LinkReceipt(41, new DateOnly(2026, 12, 21), "NGATA C", "****7788");

        verification.CompleteLink(new DateOnly(2026, 12, 21), null, receipt, Taylor, At.AddDays(6));

        verification.Link!.Completed.ShouldBe(new LinkCompletion(
            new DateOnly(2026, 12, 21), 8, "Taylor Admin", At.AddDays(6), null, receipt));
        verification.LinkReceiptTransactionId.ShouldBe(41);
    }

    [Test]
    public void AFirstPayment_CompletedWithNeitherAReceiptNorANote_IsRefusedAtNote_AndWithANote_IsNot()
    {
        var verification = Verify(new LinkStatement(LinkMechanism.FirstPayment, null, null));

        verification.CompletionRefusalsOf(Today, null, false, Today)
            .ShouldBe([new DueDiligenceRefusal("Note", VerificationLink.FirstPaymentNoteMessage)]);
        verification.CompletionRefusalsOf(Today, "The bank statement the Customer sent shows it.", false, Today).ShouldBeEmpty();
        verification.CompletionRefusalsOf(Today, null, true, Today).ShouldBeEmpty();
    }

    [TestCase(LinkMechanism.Biometric)]
    [TestCase(LinkMechanism.InPersonVisit)]
    [TestCase(LinkMechanism.Other)]
    public void AReceipt_OnAnotherMechanism_IsRefusedAtReceipt(LinkMechanism mechanism)
    {
        var verification = Verify(new LinkStatement(mechanism, "Note.", null));

        verification.CompletionRefusalsOf(Today, null, true, Today)
            .ShouldBe([new DueDiligenceRefusal("Receipt", VerificationLink.ReceiptMechanismMessage)]);
        Should.Throw<DomainException>(() => verification.CompleteLink(
            Today, null, new LinkReceipt(41, Today, null, null), Taylor, At));
        verification.Link!.IsOpen.ShouldBeTrue();
    }
}
