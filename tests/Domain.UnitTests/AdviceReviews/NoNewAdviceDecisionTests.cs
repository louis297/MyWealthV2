using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceReviews;

/// <summary>Advice-review R29 to R31: a no-new-advice decision of one person, the reasons it closes and what it keeps.</summary>
public class NoNewAdviceDecisionTests
{
    private const int Tenant = 1;
    private const int Customer = 10;
    private const string ReasonsMessage = "Reasons must name open advice review reasons of this customer.";

    private static readonly DateTimeOffset At = new(2027, 3, 11, 1, 10, 0, TimeSpan.Zero);
    private static readonly AdvicePerson Alex = new(8, "Alex Adviser");
    private static readonly AdviceReviewCloser Closer = new("6f1c1f0e-0000-0000-0000-000000000008", "Alex Adviser");

    private static AdviceReviewReason Scheduled() =>
        AdviceReviewReason.RaiseScheduledReview(Tenant, Customer, 20, new DateOnly(2027, 3, 10), "{}", At.AddDays(-1));

    private static AdviceReviewReason ByHand(int customer = Customer) =>
        AdviceReviewReason.RaiseByPerson(Tenant, customer, Alex, "Raised.", At.AddDays(-1));

    private static NoNewAdviceDecision Decide(
        IReadOnlyCollection<AdviceReviewReason> reasons, string? note = "Nothing changed.", bool hasAdviceLookedAt = true,
        AdviceReviewReason? stillNotInForce = null) =>
        NoNewAdviceDecision.Decide(
            Tenant, Customer, Alex, Closer, note, At,
            reasons.Select(reason => (reason, ReferenceEquals(reason, stillNotInForce))).ToList(), hasAdviceLookedAt, 30, 40);

    [Test]
    public void ADecision_KeepsThePerson_TheNote_AndWhatTheyHadInFrontOfThem_AndClosesItsReasons()
    {
        AdviceReviewReason[] reasons = [Scheduled(), ByHand()];

        var decision = Decide(reasons, "  The goal is as before. ");

        decision.PublicId.ShouldNotBe(Guid.Empty);
        (decision.TenantId, decision.CustomerId, decision.Note, decision.DecidedAt)
            .ShouldBe((Tenant, Customer, "The goal is as before.", At));
        (decision.DecidedByUserId, decision.DecidedByName).ShouldBe((8, "Alex Adviser"));
        (decision.FactFindVersionId, decision.AssessmentId).ShouldBe((30, 40));
        decision.DomainEvents.ShouldBeEmpty();
        foreach (var reason in reasons)
        {
            (reason.Status, reason.ClosedHow, reason.ClosedAt)
                .ShouldBe((AdviceReviewReasonStatus.Closed, AdviceReviewClosedHow.Decision, At));
            (reason.ClosedBy, reason.ClosedByName).ShouldBe((Closer.Id, "Alex Adviser"));
            reason.ClosedByDecision.ShouldBeSameAs(decision);
            reason.ClosedByAdviceRecordId.ShouldBeNull();
        }
    }

    [Test]
    public void AClosedReason_ARepeat_AReasonOfAnotherCustomer_And51Reasons_AreRefused_AndCloseNothing()
    {
        var closed = Scheduled();
        Decide([closed]);
        var open = ByHand();
        AdviceReviewReason[][] refused =
        [
            [open, closed], [open, open], [open, ByHand(11)], [open, .. Enumerable.Range(0, 50).Select(_ => ByHand())]
        ];

        foreach (var reasons in refused)
        {
            Should.Throw<DomainException>(() => Decide(reasons)).Message.ShouldBe(ReasonsMessage);
        }

        open.Status.ShouldBe(AdviceReviewReasonStatus.Open);
        Decide([.. Enumerable.Range(0, 49).Select(_ => ByHand()), open]);
        open.Status.ShouldBe(AdviceReviewReasonStatus.Closed);
    }

    [Test]
    public void AnAccountOnAdviceThatIsStillNotInForce_IsRefused_AndClosesNothing()
    {
        var account = AdviceReviewReason.RaiseAdviceNotInForce(Tenant, Customer, 20, 50, "{}", At.AddDays(-1));
        var other = Scheduled();

        Should.Throw<DomainException>(() => Decide([other, account], stillNotInForce: account)).Message.ShouldBe(
            "An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none.");

        (other.Status, account.Status).ShouldBe((AdviceReviewReasonStatus.Open, AdviceReviewReasonStatus.Open));
        Decide([other, account]);
        account.Status.ShouldBe(AdviceReviewReasonStatus.Closed);
    }

    [Test]
    public void ADecisionWithNoReason_NeedsAdviceThatIsLookedAt()
    {
        Decide([]).Note.ShouldBe("Nothing changed.");
        Should.Throw<DomainException>(() => Decide([], hasAdviceLookedAt: false))
            .Message.ShouldBe("Name a reason, or give the customer advice first.");
        Decide([ByHand()], hasAdviceLookedAt: false).ShouldNotBeNull();
    }

    [Test]
    public void ADecision_NeedsANoteOf1To2000Characters()
    {
        foreach (var note in new[] { null, "", " \n ", new string('n', 2001) })
        {
            Should.Throw<DomainException>(() => Decide([], note))
                .Message.ShouldBe("Note is required and must be at most 2000 characters.");
        }

        Decide([], new string('n', 2000)).Note.Length.ShouldBe(2000);
    }
}
