using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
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

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 4, 9), null, April8, null, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "closedThrough cannot be later than 2026-04-08 (UTC), the last final day."));
        tenant.ClosedThrough.ShouldBeNull();

        var c1 = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, null, TinaAdmin, On10April);
        (c1.Kind, c1.ClosedThroughBefore, c1.ClosedThroughAfter, c1.Note)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)null, (DateOnly?)new DateOnly(2026, 3, 31), (string?)null));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April18, null, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "The period is already closed through 2026-03-31."));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), null, April18, null, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));

        var c2 = tenant.ChangeCloseDate(
            new DateOnly(2026, 2, 28), "Sale of 20 March has the wrong quantity", April18, null, TinaAdmin, On20April);
        (c2.Kind, c2.ClosedThroughBefore, c2.ClosedThroughAfter, c2.Note).ShouldBe((
            CloseDateChangeKind.Reopen, (DateOnly?)new DateOnly(2026, 3, 31), (DateOnly?)new DateOnly(2026, 2, 28),
            (string?)"Sale of 20 March has the wrong quantity"));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 2, 28));

        var c3 = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April18, null, TinaAdmin, On20April);
        (c3.Kind, c3.ClosedThroughBefore, c3.ClosedThroughAfter)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)new DateOnly(2026, 2, 28), (DateOnly?)new DateOnly(2026, 3, 31)));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));
    }

    [Test]
    public void ACloseFromNone_IsAClose_WithNoDateBefore()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 1, 31), null, April8, null, TinaAdmin, On10April);

        (change.Kind, change.ClosedThroughBefore, change.ClosedThroughAfter)
            .ShouldBe((CloseDateChangeKind.Close, (DateOnly?)null, (DateOnly?)new DateOnly(2026, 1, 31)));
    }

    [Test]
    public void ACloseWithANote_KeepsTheNoteTrimmed()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), "  Quarter one  ", April8, null, TinaAdmin, On10April);

        change.Note.ShouldBe("Quarter one");
    }

    [Test]
    public void AReopeningToNone_OpensEverything()
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        var change = tenant.ChangeCloseDate(null, "Open everything", April18, null, TinaAdmin, On20April);

        (change.Kind, change.ClosedThroughBefore, change.ClosedThroughAfter, change.Note).ShouldBe((
            CloseDateChangeKind.Reopen, (DateOnly?)new DateOnly(2026, 3, 31), (DateOnly?)null, (string?)"Open everything"));
        tenant.ClosedThrough.ShouldBeNull();
    }

    [Test]
    public void NoneWhenThereIsNoCloseDate_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(null, "Nothing", April8, null, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "No period is closed."));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AReopeningWithoutANote_IsRefused(string? note)
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), note, April18, null, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        Refusal(() => tenant.ChangeCloseDate(null, note, April18, null, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, "A note is required to move the close date back."));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));
    }

    [Test]
    public void ANoteOf201Characters_IsRefused_On200ItIsKept()
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), new string('n', 201), April18, null, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.NoteField, Tenant.NoteLengthMessage));
        tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), new string('n', 200), April18, null, TinaAdmin, On20April)
            .Note!.Length.ShouldBe(200);
    }

    [Test]
    public void ACloseWithANoteOfSpacesOnly_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), "   ", April8, null, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.NoteField, Tenant.NoteLengthMessage));
        tenant.ClosedThrough.ShouldBeNull();
    }

    [Test]
    public void TheLastFinalDay_IsAccepted_AndTheDayAfter_IsRefused()
    {
        var tenant = NewTenant();

        Refusal(() => tenant.ChangeCloseDate(April8.AddDays(1), null, April8, null, TinaAdmin, On10April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, "closedThrough cannot be later than 2026-04-08 (UTC), the last final day."));
        tenant.ChangeCloseDate(April8, null, April8, null, TinaAdmin, On10April).ClosedThroughAfter.ShouldBe(April8);
        tenant.ClosedThrough.ShouldBe(April8);
    }

    [Test]
    public void AnEarlierDateThanTheFirstTransaction_IsAccepted()
    {
        var tenant = NewTenant();

        tenant.ChangeCloseDate(new DateOnly(1990, 1, 1), null, April8, null, TinaAdmin, On10April);

        tenant.ClosedThrough.ShouldBe(new DateOnly(1990, 1, 1));
    }

    [Test]
    public void TheRecord_CarriesTheTenantThePersonAndTheTimeItWasGiven()
    {
        var tenant = NewTenant();

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, null, TinaAdmin, On10April);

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

        var first = tenant.ChangeCloseDate(new DateOnly(2026, 2, 28), null, April8, null, TinaAdmin, On10April);
        var second = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, null, TinaAdmin, On10April);

        first.PublicId.ShouldNotBe(second.PublicId);
    }

    /// <summary>Closed-day valuations example 2 as calls: the floor is the stored-through date of the Tenant.</summary>
    [Test]
    public void Example2_AReopeningStopsAtTheStoredThroughDate_AndACloseHasNoFloor()
    {
        var tenant = Closed(new DateOnly(2026, 3, 31));
        var storedThroughMarch = new DateOnly(2026, 3, 31);
        const string marchFloor =
            "The close date cannot move back before 2026-03-31 (UTC): valuations of External accounts are stored through that day.";

        Refusal(() => tenant.ChangeCloseDate(
                new DateOnly(2026, 2, 28), "Sale of 20 March has the wrong quantity", April18, storedThroughMarch, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, marchFloor));
        Refusal(() => tenant.ChangeCloseDate(null, "Open everything", April18, storedThroughMarch, TinaAdmin, On20April))
            .ShouldBe((CloseDateChangeException.ClosedThroughField, marchFloor));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));

        var may6 = new DateOnly(2026, 5, 6);
        var on8May = new DateTimeOffset(2026, 5, 8, 9, 0, 0, TimeSpan.Zero);
        var f1 = tenant.ChangeCloseDate(new DateOnly(2026, 4, 30), null, may6, storedThroughMarch, TinaAdmin, on8May);
        f1.Kind.ShouldBe(CloseDateChangeKind.Close);
        var f2 = tenant.ChangeCloseDate(
            new DateOnly(2026, 3, 31), "April is not reconciled yet", may6, storedThroughMarch, TinaAdmin, on8May.AddMinutes(30));
        (f2.Kind, f2.ClosedThroughAfter).ShouldBe((CloseDateChangeKind.Reopen, (DateOnly?)new DateOnly(2026, 3, 31)));
        tenant.ChangeCloseDate(new DateOnly(2026, 4, 30), null, may6, storedThroughMarch, TinaAdmin, on8May.AddHours(1));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 4, 30));

        // After the run of Friday 8 May, E1 and E2 are stored through 30 April.
        Refusal(() => tenant.ChangeCloseDate(
                new DateOnly(2026, 4, 15), "Check April", new DateOnly(2026, 5, 9), new DateOnly(2026, 4, 30), TinaAdmin,
                new DateTimeOffset(2026, 5, 11, 9, 0, 0, TimeSpan.Zero)))
            .ShouldBe((CloseDateChangeException.ClosedThroughField,
                "The close date cannot move back before 2026-04-30 (UTC): valuations of External accounts are stored through that day."));
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 4, 30));
    }

    /// <summary>Fund-units R39: a close stops before the first day whose unit price is not settled; a reopening does not.</summary>
    [Test]
    public void AClose_OnOrAfterTheDayOfAnUnsettledUnitPrice_IsRefused_AndAReopeningIsNot()
    {
        var tenant = NewTenant();
        var unsettled = new UnsettledUnitPrice("North Balanced Fund", new DateOnly(2026, 3, 11));
        const string message =
            "The unit price of North Balanced Fund is not settled for 2026-03-11 yet. The period can be closed through 2026-03-10.";
        foreach (var day in new[] { new DateOnly(2026, 3, 11), new DateOnly(2026, 3, 31) })
        {
            Refusal(() => tenant.ChangeCloseDate(day, null, April8, null, TinaAdmin, On10April, unsettled))
                .ShouldBe((CloseDateChangeException.ClosedThroughField, message));
        }

        tenant.ChangeCloseDate(new DateOnly(2026, 3, 10), null, April8, null, TinaAdmin, On10April, unsettled);
        tenant.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 10));
        tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April8, null, TinaAdmin, On10April);
        tenant.ChangeCloseDate(new DateOnly(2026, 3, 20), "Checked", April18, null, TinaAdmin, On20April, unsettled)
            .Kind.ShouldBe(CloseDateChangeKind.Reopen);
    }

    [Test]
    public void AClose_IsAcceptedWhateverTheStoredThroughDate()
    {
        var tenant = Closed(new DateOnly(2026, 2, 28));

        var change = tenant.ChangeCloseDate(new DateOnly(2026, 3, 31), null, April18, new DateOnly(2026, 4, 15), TinaAdmin, On20April);

        (change.Kind, change.ClosedThroughAfter).ShouldBe((CloseDateChangeKind.Close, (DateOnly?)new DateOnly(2026, 3, 31)));
    }

    private static Tenant NewTenant() => Tenant.Create("North Advisory", "north-advisory", Currency.Create("NZD", "New Zealand Dollar", 2));

    private static Tenant Closed(DateOnly closedThrough)
    {
        var tenant = NewTenant();
        tenant.ChangeCloseDate(closedThrough, null, April18, null, TinaAdmin, On10April);
        return tenant;
    }

    private static (string Field, string Message) Refusal(Func<CloseDateChange> change)
    {
        var exception = Should.Throw<CloseDateChangeException>(() => change());
        return (exception.Field, exception.Message);
    }
}
