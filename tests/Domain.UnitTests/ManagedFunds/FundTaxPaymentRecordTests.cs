using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R29 and R46 (docs/features/fund-tax.md): what a line of the bank settles of the quarters it paid, and its
/// difference.</summary>
public class FundTaxPaymentRecordTests
{
    private const int Admin = 41;

    private static BankStatementLine Line(BankLineDirection direction, decimal amount)
    {
        var line = BankStatementLine.Receive(
            DealingFixtures.TenantId, 9, "simulator", "w-L31", new DateOnly(2028, 1, 20), direction, amount, "NZD", "Inland Revenue", "****1100",
            "PIE 2028 Q3", At);
        line.Id = 50;
        if (direction == BankLineDirection.Debit)
        {
            line.MarkUnknown(UnmatchedReason.UnknownPayment);
        }
        else
        {
            line.MarkUnmatched(UnmatchedReason.NoReference);
        }

        return line;
    }

    private static BankStatementLine Debit(decimal amount) => Line(BankLineDirection.Debit, amount);

    private static BankStatementLine Credit(decimal amount) => Line(BankLineDirection.Credit, amount);

    private static FundTaxQuarter WithId(FundTaxQuarter quarter, int id)
    {
        quarter.Id = id;
        return quarter;
    }

    /// <summary>Quarter 3: the fund owes 120.53.</summary>
    private static FundTaxQuarter Third() => WithId(Applied(), 61);

    /// <summary>Quarter 4: the fund owes 389.90.</summary>
    private static FundTaxQuarter Fourth() => WithId(AppliedFourthQuarter(), 62);

    /// <summary>A quarter of credits: Inland Revenue owes the fund 51.87.</summary>
    private static FundTaxQuarter Credits() => WithId(AppliedCredits(), 63);

    private static FundTaxPayment Record(BankStatementLine line, string? reason, params FundTaxSettlement[] settlements)
    {
        var payment = FundTaxPayment.Of(line, settlements, reason);
        payment.Record(801, Admin, At.AddDays(18));
        return payment;
    }

    private static void ShouldRefuse(string field, string message, BankStatementLine line, string? reason, params FundTaxSettlement[] settlements)
    {
        var exception = Should.Throw<FundTaxPaymentFieldException>(() => FundTaxPayment.Of(line, settlements, reason));
        (exception.Field, exception.Message).ShouldBe((field, message));
    }

    [Test]
    public void ALineOfTheTax_SettlesTheQuarter()
    {
        var quarter = Third();
        (quarter.Outstanding, quarter.PaidAmount).ShouldBe((120.53m, 0m));

        var payment = Record(Debit(120.53m), null, new FundTaxSettlement(quarter, 120.53m));

        payment.PublicId.ShouldNotBe(Guid.Empty);
        (payment.TenantId, payment.ManagedFundId, payment.StatementLineId, payment.TransactionId, payment.RecordedByUserId, payment.RecordedAt)
            .ShouldBe((quarter.TenantId, quarter.ManagedFundId, 50, 801, Admin, At.AddDays(18)));
        (payment.Amount, payment.Difference, payment.DifferenceReason).ShouldBe((120.53m, 0m, null));
        payment.Parts.Select(part => (part.TenantId, part.FundTaxQuarterId, part.Amount)).ShouldBe([(quarter.TenantId, 61, 120.53m)]);
        (quarter.Outstanding, quarter.PaidAmount, quarter.PaymentStatus, quarter.PaymentRecordedAt)
            .ShouldBe((0m, 120.53m, FundTaxPaymentStatus.Recorded, At.AddDays(18)));
        quarter.Allowed.ShouldBe([FundTaxQuarterStep.MakeExitNotices]);
    }

    /// <summary>R46: interest that was paid with the tax is the difference, and the quarter is settled.</summary>
    [Test]
    public void ALineWithInterestInIt_HasADifference_WithItsReason()
    {
        var quarter = Third();

        var payment = Record(Debit(121.80m), "  Interest for paying late.  ", new FundTaxSettlement(quarter, 120.53m));

        (payment.Amount, payment.Difference, payment.DifferenceReason).ShouldBe((121.80m, 1.27m, "Interest for paying late."));
        quarter.PaymentStatus.ShouldBe(FundTaxPaymentStatus.Recorded);
    }

    /// <summary>R29: a quarter that is settled in part waits for the rest.</summary>
    [Test]
    public void TwoLines_SettleAQuarterInParts()
    {
        var quarter = Third();

        Record(Debit(100m), null, new FundTaxSettlement(quarter, 100m));

        (quarter.Outstanding, quarter.PaidAmount, quarter.PaymentStatus, quarter.PaymentRecordedAt).ShouldBe((20.53m, 100m, FundTaxPaymentStatus.Due, null));
        quarter.Allowed.ShouldContain(FundTaxQuarterStep.RecordPayment);
        ShouldRefuse(
            "Quarters", "20.54 NZD is more than the 20.53 NZD outstanding of quarter 3 of tax year 2028.", Debit(20.54m), null,
            new FundTaxSettlement(quarter, 20.54m));

        Record(Debit(20.53m), null, new FundTaxSettlement(quarter, 20.53m));

        (quarter.Outstanding, quarter.PaidAmount, quarter.PaymentStatus).ShouldBe((0m, 120.53m, FundTaxPaymentStatus.Recorded));
        Should.Throw<FundTaxQuarterStatusException>(() => FundTaxPayment.Of(Debit(1m), [new FundTaxSettlement(quarter, 1m)], null))
            .Message.ShouldBe("This quarter has no payment to record.");
    }

    [Test]
    public void OneLine_SettlesTwoQuarters()
    {
        var (third, fourth) = (Third(), Fourth());

        var payment = Record(Debit(510.43m), null, new FundTaxSettlement(third, 120.53m), new FundTaxSettlement(fourth, 389.90m));

        payment.Difference.ShouldBe(0m);
        payment.Parts.Select(part => (part.FundTaxQuarterId, part.Amount)).ShouldBe([(61, 120.53m), (62, 389.90m)]);
        new[] { third, fourth }.ShouldAllBe(quarter => quarter.PaymentStatus == FundTaxPaymentStatus.Recorded);
    }

    /// <summary>R29: Inland Revenue took the refund of one quarter off the tax of another.</summary>
    [Test]
    public void ATaxAndARefund_AreNetted()
    {
        var (third, credits) = (Third(), Credits());

        var payment = Record(Debit(68.66m), null, new FundTaxSettlement(third, 120.53m), new FundTaxSettlement(credits, 51.87m));

        (payment.Amount, payment.Difference).ShouldBe((68.66m, 0m));
        payment.Parts.Select(part => part.Amount).ShouldBe([120.53m, -51.87m]);
        (credits.PaidAmount, credits.Outstanding, credits.PaymentStatus).ShouldBe((-51.87m, 0m, FundTaxPaymentStatus.Recorded));

        // The other way round: what is left of the refund comes in, and the tax is settled with it.
        var partly = Third();
        var refund = Record(Credit(1.87m), null, new FundTaxSettlement(partly, 50m), new FundTaxSettlement(Credits(), 51.87m));
        (refund.Amount, refund.Difference, partly.Outstanding).ShouldBe((-1.87m, 0m, 70.53m));
    }

    /// <summary>R46: a refund with interest in it, and one that is less than the fund is owed. Only the second lowers the net asset
    /// value.</summary>
    [TestCase(52.40, -0.53)]
    [TestCase(40.00, 11.87)]
    public void ARefund_MayBeMoreOrLess_ThanTheFundIsOwed(decimal amount, decimal difference)
    {
        var quarter = Credits();

        var payment = Record(Credit(amount), "As Inland Revenue states.", new FundTaxSettlement(quarter, 51.87m));

        (payment.Amount, payment.Difference, quarter.PaymentStatus).ShouldBe((-amount, difference, FundTaxPaymentStatus.Recorded));
    }

    /// <summary>R46: what is settled without money raises the unit price, so a payment settles at most 1.00 beyond its line.</summary>
    [Test]
    public void APayment_SettlesALittleMoreThanItsLine_AndNotALot()
    {
        var quarter = Third();
        ShouldRefuse(
            "Quarters", "The line is 119.52 NZD, and a payment settles at most 1.00 NZD more than its line. These amounts are 120.53 NZD.", Debit(119.52m),
            "Rounded.", new FundTaxSettlement(quarter, 120.53m));
        quarter.Outstanding.ShouldBe(120.53m);

        Record(Debit(119.53m), "Rounded.", new FundTaxSettlement(quarter, 120.53m)).Difference.ShouldBe(-1.00m);

        quarter.PaymentStatus.ShouldBe(FundTaxPaymentStatus.Recorded);
    }

    [Test]
    public void ADifference_NeedsAReason_AndNothingElseTakesOne()
    {
        foreach (var missing in new[] { null, "", "   " })
        {
            ShouldRefuse("DifferenceReason", "Give a reason for the difference of 1.27 NZD.", Debit(121.80m), missing, new FundTaxSettlement(Third(), 120.53m));
        }

        ShouldRefuse("DifferenceReason", "DifferenceReason must be 1 to 200 characters.", Debit(121.80m), new string('r', 201), new FundTaxSettlement(Third(), 120.53m));
        ShouldRefuse("DifferenceReason", "This payment has no difference to explain.", Debit(120.53m), "Interest.", new FundTaxSettlement(Third(), 120.53m));
        Record(Debit(120.53m), "  ", new FundTaxSettlement(Third(), 120.53m)).DifferenceReason.ShouldBeNull();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(1.005)]
    public void AnAmount_IsAboveZero_WithTwoDecimals(decimal amount) =>
        ShouldRefuse("Quarters", "An amount must be above 0, with at most 2 decimals.", Debit(100m), null, new FundTaxSettlement(Third(), amount));

    [Test]
    public void TheQuarters_AreNamedOnce_AndAreNotANetOfNothing()
    {
        var third = Third();

        ShouldRefuse("Quarters", "Name at least one quarter.", Debit(100m), null);
        ShouldRefuse("Quarters", "A quarter is named twice.", Debit(100m), null, new FundTaxSettlement(third, 50m), new FundTaxSettlement(third, 50m));
        ShouldRefuse(
            "Quarters", "These amounts cancel each other out, and a line of the bank has an amount.", Debit(1m), "Interest.",
            new FundTaxSettlement(third, 51.87m), new FundTaxSettlement(Credits(), 51.87m));
    }

    /// <summary>R29: the line goes the way of the net, and nothing of the platform explains it.</summary>
    [Test]
    public void ALineThatGoesTheOtherWay_OrIsExplained_CannotPay()
    {
        const string message = "This line cannot pay the tax of a fund.";

        ShouldRefuse("StatementLineId", message, Credit(120.53m), null, new FundTaxSettlement(Third(), 120.53m));
        ShouldRefuse("StatementLineId", message, Debit(51.87m), null, new FundTaxSettlement(Credits(), 51.87m));
        var matched = Debit(120.53m);
        matched.MatchToFundTax(12, 801, 61, Admin, At);
        ShouldRefuse("StatementLineId", message, matched, null, new FundTaxSettlement(Third(), 120.53m));
        Should.Throw<FundTaxQuarterStatusException>(() => FundTaxPayment.Of(Debit(1m), [new FundTaxSettlement(WithOutcomes(), 1m)], null))
            .Message.ShouldBe("This quarter has no payment to record.");
    }

    [Test]
    public void TheEntry_HasTheAmountOfTheLine()
    {
        var payment = FundTaxPayment.Of(Debit(121.80m), [new FundTaxSettlement(Third(), 120.53m)], "Interest.");

        var posted = Transaction.PostFundTaxPayment(DealingFixtures.FundAccount(), payment, Debit(121.80m), At);

        (posted.Type, posted.Memo, posted.SourceKind, posted.SourcePublicId, posted.CashLegs.Single().Amount)
            .ShouldBe((TransactionType.TransferOut, "PIE tax", TransactionSourceKind.FundTaxPayment, payment.PublicId, -121.80m));
    }
}
