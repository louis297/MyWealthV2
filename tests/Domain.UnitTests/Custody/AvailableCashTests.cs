using MyWealthV2.Domain.Custody;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Custody;

/// <summary>Withdrawals R35–R37: available cash.</summary>
public class AvailableCashTests
{
    [TestCase(1000, 300, 0, 700)]
    [TestCase(1000, 0, 0, 1000)]
    [TestCase(300, 300, 0, 0)]
    // Advisory fee collection R16, §1.1: A after the run of 2 May, after the deposit, and B with its withdrawal.
    [TestCase(0, 0, 195.89, -195.89)]
    [TestCase(1000, 0, 195.89, 804.11)]
    [TestCase(900, 900, 64.38, -64.38)]
    public void Of_IsTheCashSumMinusReservedMinusTheUnpaidFee(decimal sum, decimal reserved, decimal unpaid, decimal available) =>
        AvailableCash.Of(sum, reserved, unpaid).ShouldBe(available);

    [TestCase(700, 300, 0, true)]
    [TestCase(300, 300, 0, true)]
    [TestCase(299.99, 300, 0, false)]
    [TestCase(0, 0, 0, true)]
    [TestCase(-0.01, 0, 0, false)]
    [TestCase(195.89, 0, 195.89, true)]
    [TestCase(195.88, 0, 195.89, false)]
    [TestCase(495.89, 300, 195.89, true)]
    [TestCase(495.88, 300, 195.89, false)]
    public void Allows_WhenTheSumAfterTheWriteCoversTheReservationAndTheUnpaidFee(
        decimal after, decimal reserved, decimal unpaid, bool allowed) =>
        AvailableCash.Allows(after, reserved, unpaid).ShouldBe(allowed);

    // Orders R44.
    [TestCase(6200, 1055.25, 0, 2000, 3144.75)]
    [TestCase(1000, 0, 0, 0, 1000)]
    [TestCase(1000, 300, 0, 700, 0)]
    [TestCase(4985, 4221, 0, 985, 0)]
    [TestCase(100, 0, 0, 500, 0)]
    // Advisory fee collection R16: the unpaid fee comes off first, and the result is never below 0.
    [TestCase(1000, 0, 195.89, 0, 804.11)]
    [TestCase(1000, 0, 195.89, 500, 304.11)]
    [TestCase(0, 0, 195.89, 0, 0)]
    public void Withdrawable_IsAvailableCashMinusUnsettledCash_AndNeverBelowZero(
        decimal sum, decimal reserved, decimal unpaid, decimal unsettled, decimal withdrawable) =>
        AvailableCash.Withdrawable(sum, reserved, unpaid, unsettled).ShouldBe(withdrawable);

    // Orders R45.
    [TestCase(985, 0, 0, 985, true)]
    [TestCase(984.99, 0, 0, 985, false)]
    [TestCase(2040.25, 1055.25, 0, 985, true)]
    [TestCase(2040.24, 1055.25, 0, 985, false)]
    [TestCase(0, 0, 0, 0, true)]
    [TestCase(1180.89, 0, 195.89, 985, true)]
    [TestCase(1180.88, 0, 195.89, 985, false)]
    public void AllowsLeaving_WhenTheSumAfterTheWriteKeepsTheReservedTheUnpaidAndTheUnsettledCash(
        decimal after, decimal reserved, decimal unpaid, decimal unsettled, bool allowed) =>
        AvailableCash.AllowsLeaving(after, reserved, unpaid, unsettled).ShouldBe(allowed);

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
