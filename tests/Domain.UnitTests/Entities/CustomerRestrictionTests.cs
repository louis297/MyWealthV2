using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-decision R30 to R32: the restriction of a Customer.</summary>
public class CustomerRestrictionTests
{
    private static readonly DateTimeOffset At = new(2027, 3, 10, 0, 30, 0, TimeSpan.Zero);

    [Test]
    public void Set_IsInForce_WithTheReasonTrimmed_AndWhoAndWhen()
    {
        var id = Guid.NewGuid();

        var restriction = CustomerRestriction.Set(7, 42, "  Looking at the source of funds. ", 5, "Taylor Admin", At, id);

        restriction.PublicId.ShouldBe(id);
        restriction.TenantId.ShouldBe(7);
        restriction.CustomerId.ShouldBe(42);
        restriction.Reason.ShouldBe("Looking at the source of funds.");
        restriction.SetByUserId.ShouldBe(5);
        restriction.SetByName.ShouldBe("Taylor Admin");
        restriction.SetAt.ShouldBe(At);
        restriction.InForce.ShouldBeTrue();
        restriction.LiftedByUserId.ShouldBeNull();
        restriction.LiftedByName.ShouldBeNull();
        restriction.LiftedAt.ShouldBeNull();
        restriction.LiftNote.ShouldBeNull();
    }

    [Test]
    public void Set_WithoutAPublicId_GetsOne()
    {
        CustomerRestriction.Set(7, 42, "Reason.", 5, "Taylor Admin", At).PublicId.ShouldNotBe(Guid.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Set_RefusesNoReason(string? reason)
    {
        Should.Throw<DomainException>(() => CustomerRestriction.Set(7, 42, reason, 5, "Taylor Admin", At))
            .Message.ShouldBe(CustomerRestriction.ReasonMessage);
    }

    [Test]
    public void Set_TakesAReasonOf1000_AndRefusesOneOf1001()
    {
        CustomerRestriction.Set(7, 42, new string('r', 1000), 5, "Taylor Admin", At).Reason.Length.ShouldBe(1000);

        Should.Throw<DomainException>(() => CustomerRestriction.Set(7, 42, new string('r', 1001), 5, "Taylor Admin", At));
    }

    [Test]
    public void Lift_KeepsWhoWhenAndTheNoteTrimmed_AndIsNoLongerInForce()
    {
        var restriction = CustomerRestriction.Set(7, 42, "Reason.", 5, "Taylor Admin", At);
        var later = At.AddDays(3);

        restriction.Lift(5, "Taylor Admin", later, " Source of funds confirmed. ");

        restriction.InForce.ShouldBeFalse();
        restriction.LiftedByUserId.ShouldBe(5);
        restriction.LiftedByName.ShouldBe("Taylor Admin");
        restriction.LiftedAt.ShouldBe(later);
        restriction.LiftNote.ShouldBe("Source of funds confirmed.");
        restriction.Reason.ShouldBe("Reason.");
    }

    [Test]
    public void Lift_Twice_IsRefused_AndKeepsTheFirstLift()
    {
        var restriction = CustomerRestriction.Set(7, 42, "Reason.", 5, "Taylor Admin", At);
        restriction.Lift(5, "Taylor Admin", At.AddDays(1), "First.");

        Should.Throw<DomainException>(() => restriction.Lift(6, "Tia Admin", At.AddDays(2), "Second."))
            .Message.ShouldBe(CustomerRestriction.LiftedMessage);

        restriction.LiftedByUserId.ShouldBe(5);
        restriction.LiftNote.ShouldBe("First.");
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void Lift_RefusesNoNote_AndStaysInForce(string? note)
    {
        var restriction = CustomerRestriction.Set(7, 42, "Reason.", 5, "Taylor Admin", At);

        Should.Throw<DomainException>(() => restriction.Lift(5, "Taylor Admin", At, note))
            .Message.ShouldBe(CustomerRestriction.NoteMessage);

        restriction.InForce.ShouldBeTrue();
    }

    [Test]
    public void Lift_RefusesANoteOf1001()
    {
        var restriction = CustomerRestriction.Set(7, 42, "Reason.", 5, "Taylor Admin", At);

        Should.Throw<DomainException>(() => restriction.Lift(5, "Taylor Admin", At, new string('n', 1001)));
    }
}
