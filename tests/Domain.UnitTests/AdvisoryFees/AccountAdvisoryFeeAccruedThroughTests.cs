using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R17: the account's accrued-through date only moves forward, only on a Custodial
/// account, and never after its valued-through date.</summary>
public class AccountAdvisoryFeeAccruedThroughTests
{
    private static readonly DateOnly Day = new(2027, 1, 18);

    private static Account ValuedThrough(DateOnly through)
    {
        var account = AdvisoryFeeAccrualTests.Custodial();
        account.MarkValued(through, null);
        return account;
    }

    [Test]
    public void MarkAdvisoryFeeAccrued_MovesForward_AndNeverBack()
    {
        var account = ValuedThrough(Day.AddDays(10));
        account.AdvisoryFeeAccruedThrough.ShouldBeNull();

        account.MarkAdvisoryFeeAccrued(Day);
        account.MarkAdvisoryFeeAccrued(Day.AddDays(2));

        account.AdvisoryFeeAccruedThrough.ShouldBe(Day.AddDays(2));
        Should.Throw<DomainException>(() => account.MarkAdvisoryFeeAccrued(Day.AddDays(1)));
        account.AdvisoryFeeAccruedThrough.ShouldBe(Day.AddDays(2));
    }

    [Test]
    public void MarkAdvisoryFeeAccrued_ThroughTheValuedThroughDate_IsAccepted_AndAfterItRefused()
    {
        var account = ValuedThrough(Day);

        Should.Throw<DomainException>(() => account.MarkAdvisoryFeeAccrued(Day.AddDays(1)));
        account.MarkAdvisoryFeeAccrued(Day);

        account.AdvisoryFeeAccruedThrough.ShouldBe(Day);
    }

    [Test]
    public void MarkAdvisoryFeeAccrued_WithNoStoredValuation_IsRefused()
    {
        var account = AdvisoryFeeAccrualTests.Custodial();

        Should.Throw<DomainException>(() => account.MarkAdvisoryFeeAccrued(Day));
        account.AdvisoryFeeAccruedThrough.ShouldBeNull();
    }

    [Test]
    public void MarkAdvisoryFeeAccrued_OnAnExternalAccount_IsRefused()
    {
        var external = Account.Create(1, 2, "Bank", AccountType.Bank, CustodyMode.External,
            Currency.Create("NZD", "New Zealand Dollar", 2), null);
        external.MarkValued(Day, Day);

        Should.Throw<DomainException>(() => external.MarkAdvisoryFeeAccrued(Day));
        external.AdvisoryFeeAccruedThrough.ShouldBeNull();
    }
}
