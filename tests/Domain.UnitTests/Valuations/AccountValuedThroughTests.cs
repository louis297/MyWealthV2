using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Valuations;

/// <summary>Valuation-run R5 and closed-day-valuations R6: the valued-through date of an Account moves one day at a
/// time; on an External account only through a closed day.</summary>
public class AccountValuedThroughTests
{
    private static readonly DateOnly Day = new(2026, 3, 2);
    private static readonly DateOnly ClosedThrough = new(2026, 3, 31);

    private static Account Account(CustodyMode mode) =>
        Domain.Entities.Account.Create(1, 2, "Managed", AccountType.Brokerage, mode, Currency.Create("NZD", "New Zealand Dollar", 2),
            mode == CustodyMode.Custodial ? Reference() : null);

    private static DepositReference Reference() =>
        DepositReference.TryParse("K7M3Q9PXB", out var reference) ? reference : throw new InvalidOperationException();

    [Test]
    public void MarkValued_SetsTheFirstDay_ThenMovesOneDayAtATime()
    {
        var account = Account(CustodyMode.Custodial);
        account.ValuedThrough.ShouldBeNull();

        account.MarkValued(Day, null);
        account.MarkValued(Day.AddDays(1), null);
        account.MarkValued(Day.AddDays(2), null);

        account.ValuedThrough.ShouldBe(Day.AddDays(2));
    }

    [TestCase(CustodyMode.Custodial, 0)]
    [TestCase(CustodyMode.Custodial, -1)]
    [TestCase(CustodyMode.Custodial, 2)]
    [TestCase(CustodyMode.External, 0)]
    [TestCase(CustodyMode.External, -1)]
    [TestCase(CustodyMode.External, 2)]
    public void MarkValued_ADayThatIsNotTheNextOne_IsRefused(CustodyMode mode, int offset)
    {
        var account = Account(mode);
        account.MarkValued(Day, ClosedThrough);

        Should.Throw<DomainException>(() => account.MarkValued(Day.AddDays(offset), ClosedThrough));
        account.ValuedThrough.ShouldBe(Day);
    }

    [Test]
    public void MarkValued_OnACustodialAccount_DoesNotReadTheCloseDate()
    {
        var account = Account(CustodyMode.Custodial);

        account.MarkValued(ClosedThrough.AddDays(1), ClosedThrough);

        account.ValuedThrough.ShouldBe(ClosedThrough.AddDays(1));
    }

    [Test]
    public void MarkValued_OnAnExternalAccount_MovesThroughTheClosedDays_UpToTheCloseDate()
    {
        var account = Account(CustodyMode.External);

        account.MarkValued(ClosedThrough.AddDays(-1), ClosedThrough);
        account.MarkValued(ClosedThrough, ClosedThrough);

        account.ValuedThrough.ShouldBe(ClosedThrough);
    }

    [Test]
    public void MarkValued_OnAnExternalAccount_ADayAfterTheCloseDate_IsRefused()
    {
        var account = Account(CustodyMode.External);
        account.MarkValued(ClosedThrough, ClosedThrough);

        Should.Throw<DomainException>(() => account.MarkValued(ClosedThrough.AddDays(1), ClosedThrough));
        account.ValuedThrough.ShouldBe(ClosedThrough);
    }

    [Test]
    public void MarkValued_OnAnExternalAccount_WithNoCloseDate_IsRefused()
    {
        var account = Account(CustodyMode.External);

        Should.Throw<DomainException>(() => account.MarkValued(Day, null));
        account.ValuedThrough.ShouldBeNull();
    }
}
