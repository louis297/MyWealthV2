using MyWealthV2.Domain.Custody;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Custody;

/// <summary>Withdrawals R35–R37: available cash.</summary>
public class AvailableCashTests
{
    [TestCase(1000, 300, 700)]
    [TestCase(1000, 0, 1000)]
    [TestCase(300, 300, 0)]
    public void Of_IsTheCashSumMinusReserved(decimal sum, decimal reserved, decimal available) =>
        AvailableCash.Of(sum, reserved).ShouldBe(available);

    [TestCase(700, 300, true)]
    [TestCase(300, 300, true)]
    [TestCase(299.99, 300, false)]
    [TestCase(0, 0, true)]
    [TestCase(-0.01, 0, false)]
    public void Allows_WhenTheSumAfterTheWriteCoversTheReservation(decimal after, decimal reserved, bool allowed) =>
        AvailableCash.Allows(after, reserved).ShouldBe(allowed);

    // Orders R44.
    [TestCase(6200, 1055.25, 2000, 3144.75)]
    [TestCase(1000, 0, 0, 1000)]
    [TestCase(1000, 300, 700, 0)]
    [TestCase(4985, 4221, 985, 0)]
    [TestCase(100, 0, 500, 0)]
    public void Withdrawable_IsAvailableCashMinusUnsettledCash_AndNeverBelowZero(
        decimal sum, decimal reserved, decimal unsettled, decimal withdrawable) =>
        AvailableCash.Withdrawable(sum, reserved, unsettled).ShouldBe(withdrawable);

    // Orders R45.
    [TestCase(985, 0, 985, true)]
    [TestCase(984.99, 0, 985, false)]
    [TestCase(2040.25, 1055.25, 985, true)]
    [TestCase(2040.24, 1055.25, 985, false)]
    [TestCase(0, 0, 0, true)]
    public void AllowsLeaving_WhenTheSumAfterTheWriteKeepsTheReservedAndTheUnsettledCash(
        decimal after, decimal reserved, decimal unsettled, bool allowed) =>
        AvailableCash.AllowsLeaving(after, reserved, unsettled).ShouldBe(allowed);

    // Advisory fee collection R8: the cash that is not reserved, rounded down to the currency, and never below 0.
    [TestCase(400, 0, 2, 400)]
    [TestCase(1000, 900, 2, 100)]
    [TestCase(804.11, 0, 2, 804.11)]
    [TestCase(100.4567, 0, 2, 100.45)]
    [TestCase(100.4567, 0, 0, 100)]
    [TestCase(300, 300, 2, 0)]
    [TestCase(100, 300, 2, 0)]
    [TestCase(0, 0, 2, 0)]
    public void Collectable_IsTheCashThatIsNotReserved_RoundedDown(decimal sum, decimal reserved, int places, decimal collectable) =>
        AvailableCash.Collectable(sum, reserved, places).ShouldBe(collectable);
}
