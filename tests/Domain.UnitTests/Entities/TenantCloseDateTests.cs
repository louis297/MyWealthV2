using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Period-close R4, R7, R8, R9: a change of the close date and its record (example 3).</summary>
public class TenantCloseDateTests
{
    private const int TinaAdmin = 41;

    // Example 3: the requests made on Friday 10 April and on Monday 20 April 2026.
    private static readonly DateOnly April8 = new(2026, 4, 8);
    private static readonly DateOnly April18 = new(2026, 4, 18);
    private static readonly DateTimeOffset On10April = new(2026, 4, 10, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset On20April = new(2026, 4, 20, 2, 14, 9, TimeSpan.Zero);

    [Test]
    public void ANewTenant_HasNoCloseDate()
    {
        NewTenant().ClosedThrough.ShouldBeNull();
    }

    [Test]
    public void Example3_TheSixRequests_InOrder()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 4, 9), null, April8, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "closedThrough cannot be later than 2026-04-08 (UTC), the last final day."));
        tenant.ClosedThrough.ShouldBeNull();

        var c1 = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, TinaAdmin, On10April);
        (c1.Kind, c1.ClosedThroughBefore, c1.ClosedThroughAfter, c1.Note)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)null, (DateOnly?)new DateOnly(2026, 3, 31), (string?)null));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April18, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "The period is already closed through 2026-03-31."));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), null, April18, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));

        var c2 = tenant.ChangeCloseDate(
            new DateOnly(2026, 2, 28), "Sale of 20 March has the wrong quantity", April18, TinaAdmin, On20April);
        (c2.Kind, c2.ClosedThroughBefore, c2.ClosedThroughAfter, c2.Note).ShouldBe((
            CloseDateChangeKind.Reopen, (DateOnly?)new DateOnly(2026, 3, 31), (DateOnly?)new DateOnly(2026, 2, 28),
            (string?)"Sale of 20 March has the wrong quantity"));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 2, 28));

        var c3 = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April18, TinaAdmin, On20April);
        (c3.Kind, c3.ClosedThroughBefore, c3.ClosedThroughAfter)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)new DateOnly(2026, 2, 28), (DateOnly?)new DateOnly(2026, 3, 31)));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));
    }

    [Test]
    public void ACloseFromNone_IsAClose_WithNoDateBefore()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 1, 31), null, April8, TinaAdmin, On10April);

        (change.Kind, change.ClosedThroughBefore, change.ClosedThroughAfter)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)null, (DateOnly?)new DateOnly(2026, 1, 31)));
    }

    [Test]
    public void ACloseWithANote_KeepsTheNoteTrimmed()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), "  Quarter one  ", April8, TinaAdmin, On10April);

        change.Note.ShouldBe("Quarter one");
    }

    [Test]
    public void AReopeningToNone_OpensEverything()
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        var change = tenant.ChangeCloseDate(null, "Open everything", April18, TinaAdmin, On20April);

        (change.Kind, change.ClosedThroughBefore, change.ClosedThroughAfter, change.Note).ShouldBe((
            CloseDateChangeKind.Reopen, (DateOnly?)new DateOnly(2026, 3, 31), (DateOnly?)null, (string?)"Open everything"));
        tenant.ClosedThrough.ShouldBeNull();
    }

    [Test]
    public void NoneWhenThereIsNoCloseDate_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(null, "Nothing", April8, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "No period is closed."));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AReopeningWithoutANote_IsRefused(string? note)
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), note, April18, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        Refusal(() => tenant.ChangeCloseDate(null, note, April18, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));
    }

    [Test]
    public void ANoteOf201Characters_IsRefused_On200ItIsKept()
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), new string('n', 201), April18, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, Tenant.NoteLengthMessage));
        tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), new string('n', 200), April18, TinaAdmin, On20April)
            .Note!.Length.ShouldBe(200);
    }

    [Test]
    public void ACloseWithANoteOfSpacesOnly_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), "   ", April8, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.NoteField, Tenant.NoteLengthMessage));
        tenant.ClosedThrough.ShouldBeNull();
    }

    [Test]
    public void TheLastFinalDay_IsAccepted_AndTheDayAfter_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(April8.AddDays(1), null, April8, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "closedThrough cannot be later than 2026-04-08 (UTC), the last final day."));
        tenant.ChangeCloseDate(April8, null, April8, TinaAdmin, On10April).ClosedThroughAfter.ShouldBe(April8);
        tenant.ClosedThrough.ShouldBe(April8);
    }

    [Test]
    public void AnEarlierDateThanTheFirstTransaction_IsAccepted()
    {
        var tenant = NewTenant();

        tenant.ChangeCloseDate(new DateOnly(1990, 1, 1), null, April8, TinaAdmin, On10April);

        tenant.ClosedThrough.ShouldBe(new DateOnly(1990, 1, 1));
    }

    [Test]
    public void TheRecord_CarriesTheTenantThePersonAndTheTimeItWasGiven()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, TinaAdmin, On10April);

        change.ShouldSatisfyAllConditions(
            item => item.TenantId.ShouldBe(tenant.Id),
            item => item.ChangedByUserId.ShouldBe(TinaAdmin),
            item => item.ChangedAt.ShouldBe(On10April),
            item => item.PublicId.ShouldNotBe(Guid.Empty));
    }

    [Test]
    public void TwoChanges_HaveTwoPublicIds()
    {
        var tenant = NewTenant();

        var first = tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), null, April8, TinaAdmin, On10April);
        var second = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, TinaAdmin, On10April);

        first.PublicId.ShouldNotBe(second.PublicId);
    }

    private static Tenant NewTenant() => Tenant.Create("North Advisory", "north-advisory", Currency.Create("NZD", "New Zealand Dollar", 2));

    private static Tenant Closed(DateOnly closedThrough)
    {
        var tenant = NewTenant();
        tenant.ChangeCloseDate(closedThrough, null, April18, TinaAdmin, On10April);
        return tenant;
    }

    private static (string Field, string Message) Refusal(Func<CloseDateChange> change)
    {
        var exception = Should.Throw<CloseDateChangeException>(() => change());
        return (exception.Field, exception.Message);
    }
}
