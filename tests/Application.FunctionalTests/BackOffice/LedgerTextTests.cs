extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The numbers, times and labels of the ledger pages (back-office-ledger "Numbers and times").</summary>
public class LedgerTextTests
{
    [TestCase("230", 230)]
    [TestCase("0.12345678", 0.12345678)]
    [TestCase("-40", -40)]
    [TestCase("1.5", 1.50)]
    public void Quantity_HasUpToEightDecimals_NoTrailingZeros_NoSeparator(string expected, decimal quantity) =>
        LedgerText.Quantity(quantity).ShouldBe(expected);

    [TestCase("1581.25 USD", 1581.25)]
    [TestCase("1495.00 USD", 1495)]
    [TestCase("-400.00 USD", -400)]
    [TestCase("0.1235 USD", 0.12345)]
    [TestCase("12345.678 USD", 12345.678)]
    public void Money_HasTwoToFourDecimals_AndTheCurrency(string expected, decimal amount) =>
        LedgerText.Money(amount, "USD").ShouldBe(expected);

    [Test]
    public void Figure_IsQuantitySlashCost_AndANullCostIsNotKnown()
    {
        LedgerText.Figure(new LedgerFigure(230m, 1581.25m), "USD").ShouldBe("230 / 1581.25 USD");
        LedgerText.Figure(new LedgerFigure(30m, null), "USD").ShouldBe("30 / Not known");
    }

    [Test]
    public void Difference_SaysTooHighOrTooLow()
    {
        LedgerText.Difference(500m, "USD").ShouldBe("500.00 USD too high");
        LedgerText.Difference(86.25m, "USD").ShouldBe("86.25 USD too high");
        LedgerText.Difference(-450m, "USD").ShouldBe("450.00 USD too low");
        LedgerText.Difference(0m, "USD").ShouldBe("0.00 USD");
        LedgerText.Difference(null, "USD").ShouldBe("—");
    }

    [TestCase("ReleaseFromNothing", "A sale or a transfer out with nothing held")]
    [TestCase("NegativeQuantity", "The quantity is below 0")]
    [TestCase("NegativeCost", "The cost is below 0")]
    [TestCase("CostWithoutQuantity", "Cost is left with no quantity")]
    public void FaultLabel_NamesEachKind(string kind, string label) =>
        LedgerText.FaultLabel(kind).ShouldBe(label);

    [Test]
    public void Fault_NamesTheStepAndTheKind() =>
        LedgerText.Fault(new LedgerWalkFault("ReleaseFromNothing", 1, Guid.NewGuid(), DateTimeOffset.UnixEpoch))
            .ShouldBe("Fault at step 1: A sale or a transfer out with nothing held");

    [Test]
    public void Instant_IsUtc()
    {
        LedgerText.Instant(new DateTimeOffset(2026, 3, 10, 14, 0, 0, TimeSpan.FromHours(13))).ShouldBe("2026-03-10 01:00 UTC");
    }

    [Test]
    public void ReadLine_NamesTheTimeAndTheCounts()
    {
        var at = new DateTimeOffset(2026, 11, 29, 2, 10, 0, TimeSpan.Zero);
        LedgerText.ReadLine(at, new LedgerCheckCounts(4, 4, 2)).ShouldBe(
            "Read 2026-11-29 02:10 UTC. 4 holdings and 4 accounts walked. 2 unit registers compared.");
        LedgerText.ReadLine(at, new LedgerCheckCounts(1, 1, 1)).ShouldBe(
            "Read 2026-11-29 02:10 UTC. 1 holding and 1 account walked. 1 unit register compared.");
        LedgerText.ReadLine(at, new LedgerCheckCounts(4, 4, 0)).ShouldBe(
            "Read 2026-11-29 02:10 UTC. 4 holdings and 4 accounts walked. 0 unit registers compared.");
    }

    /// <summary>Back-office-managed-funds BO-F10.</summary>
    [Test]
    public void Account_IsItsName_AndAnAccountOfAFundNamesTheFund()
    {
        var customer = new LedgerAccountRef(Guid.NewGuid(), "E1", Guid.NewGuid(), "External", "USD");
        var fund = new LedgerAccountRef(
            Guid.NewGuid(), "North Balanced Fund USD", null, "Custodial", "USD", Guid.NewGuid(), "North Balanced Fund");

        LedgerText.Account(customer).ShouldBe("E1");
        LedgerText.Account(fund).ShouldBe("North Balanced Fund USD (fund account of North Balanced Fund)");
    }

    [Test]
    public void LeftOut_CountsTheLegs()
    {
        LedgerText.LeftOut(2).ShouldBe("2 legs of a reversed transaction and its reversal are left out of the walk.");
        LedgerText.LeftOut(1).ShouldBe("1 leg of a reversed transaction and its reversal is left out of the walk.");
    }

    [TestCase("2026-03-31T23:59:59Z", true)]
    [TestCase("2026-03-31T23:59:59.9999999Z", true)]
    [TestCase("2026-04-01T00:00:00Z", false)]
    [TestCase("2026-04-01T12:00:00+13:00", true)]
    [TestCase("2026-01-01T00:00:00Z", true)]
    public void IsInClosedPeriod_IsBeforeMidnightUtcOfTheDayAfterTheCloseDate(string bookedAt, bool closed) =>
        LedgerText.IsInClosedPeriod(DateTimeOffset.Parse(bookedAt), new DateOnly(2026, 3, 31)).ShouldBe(closed);

    [Test]
    public void IsInClosedPeriod_WithNoCloseDate_IsFalse() =>
        LedgerText.IsInClosedPeriod(DateTimeOffset.UnixEpoch, null).ShouldBeFalse();

    [Test]
    public void ClosedPeriodSentences_NameTheCloseDate()
    {
        var date = new DateOnly(2026, 3, 31);
        LedgerText.CloseDateLine(date).ShouldBe(
            "Closed through 2026-03-31 UTC. A ledger repair is not stopped by the close date: a sale in the closed period whose stored cost already differs is restated too.");
        LedgerText.FaultInClosedPeriod(date).ShouldBe(
            "The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until a firm administrator moves the close date back.");
        LedgerText.CashInClosedPeriod.ShouldBe(
            "In the closed period. It cannot be corrected until a firm administrator moves the close date back.");
    }

    [TestCase("Repair", "Ledger repair")]
    [TestCase("Entry", "Entry")]
    [TestCase("Reversal", "Reversal")]
    public void Cause_HasItsLabel(string cause, string label) => LedgerText.Cause(cause).ShouldBe(label);

    [Test]
    public void RanBy_IsThePerson_OrThePlatform()
    {
        LedgerText.RanBy(new LedgerReplayPerson(Guid.NewGuid(), "Platform Admin")).ShouldBe("Platform Admin");
        LedgerText.RanBy(null).ShouldBe("The platform");
    }

    [Test]
    public void FaultSentence_DependsOnTheCustodyMode()
    {
        LedgerText.FaultSentence("External").ShouldBe(
            "A ledger repair cannot rebuild this holding. The firm corrects the history first: it reverses the transaction at the fault, or enters the one that is missing before it.");
        LedgerText.FaultSentence("Custodial").ShouldBe(
            "A ledger repair cannot rebuild this holding. A fault on a Custodial account is not expected. Report it.");
    }
}
