using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Outside-date booking R16, R17, R19, R20: whether a late entry fits at the last instant of its day
/// (examples 2, 3, 4).</summary>
public class OutsideDateFitTests
{
    private static readonly DateTimeOffset Monday = LedgerDay.Last(new DateOnly(2026, 12, 7));

    private static DateTimeOffset Dec(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.Zero);

    private static CashWalkLeg Cash(int id, DateTimeOffset bookedAt, TransactionType type, decimal amount) =>
        new(id, PublicId(id), bookedAt, type, amount);

    [Test]
    public void Example2_K2_ThePayoutFitsOnMonday() =>
        OutsideDateBooking.FitsCash([Cash(1, Dec(7, 9), TransactionType.TransferIn, 500.00m)], Monday, -400.00m)
            .ShouldBeTrue();

    [Test]
    public void Example2_K3_ThePayoutWouldTakeMondayBelow0() =>
        OutsideDateBooking.FitsCash(
            [
                Cash(1, Dec(7, 9), TransactionType.TransferIn, 100.00m),
                Cash(2, Dec(8, 0, 10), TransactionType.TransferIn, 300.00m)
            ],
            Monday,
            -400.00m).ShouldBeFalse();

    [Test]
    public void ADeposit_FitsWhateverTheBalance() =>
        OutsideDateBooking.FitsCash([Cash(1, Dec(8, 0, 10), TransactionType.TransferOut, -50.00m)], Monday, 10.00m)
            .ShouldBeTrue();

    [Test]
    public void ALaterStepAlreadyBelow0_StopsAnEntryThatTakesCash() =>
        OutsideDateBooking.FitsCash(
            [
                Cash(1, Dec(7, 9), TransactionType.TransferIn, 500.00m),
                Cash(2, Dec(8, 0, 10), TransactionType.TransferOut, -600.00m)
            ],
            Monday,
            -100.00m).ShouldBeFalse();

    [Test]
    public void AReversedPair_CountsAsBooked()
    {
        // D1 is recalled on Tuesday after D2; as booked Monday holds D1, so the payout fits there (R16).
        OutsideDateBooking.FitsCash(
            [
                Cash(1, Dec(7, 9), TransactionType.TransferIn, 500.00m),
                Cash(2, Dec(8, 0, 5), TransactionType.TransferIn, 500.00m),
                Cash(3, Dec(8, 0, 10), TransactionType.Reversal, -500.00m)
            ],
            Monday,
            -400.00m).ShouldBeTrue();
    }

    [Test]
    public void TwoLateEntriesOfOneDay_ShareTheInstant_AndTheLaterFallsAfter() =>
        OutsideDateBooking.FitsCash(
            [
                Cash(1, Dec(7, 9), TransactionType.TransferIn, 500.00m),
                Cash(2, Monday, TransactionType.TransferOut, -400.00m)
            ],
            Monday,
            -200.00m).ShouldBeFalse();

    private static IReadOnlyList<HoldingLeg> Example4 =>
    [
        Leg(1, Dec(7, 23, 50), TransactionType.Buy, 50m, 1000m),
        Leg(2, Dec(8, 0, 5), TransactionType.StockIn, 30m, 660m)
    ];

    [Test]
    public void Example4_TheSaleOf40_FitsOnMonday_AndReleasesTheAverageOfMonday()
    {
        var fit = OutsideDateBooking.FitsHolding(Example4, Monday, TransactionType.Sell, -40m, 0m);

        fit.Fits.ShouldBeTrue();
        fit.Position.Quantity.ShouldBe(50m);
        fit.Position.Cost.ShouldBe(1000m);
        fit.Leg.ShouldNotBeNull();
        fit.Leg.Cost.ShouldBe(-800m);
        fit.Leg.BookedAt.ShouldBe(Monday);
        fit.Plan.ShouldNotBeNull();
        fit.Plan.Restatements.ShouldBeEmpty();
    }

    [Test]
    public void Example4_TheSaleOf70_DoesNotFitOnMonday() =>
        OutsideDateBooking.FitsHolding(Example4, Monday, TransactionType.Sell, -70m, 0m).Fits.ShouldBeFalse();

    [Test]
    public void Example3_TheTransferIn_Fits_AndItsPlanRestatesTheSale()
    {
        var legs = new[]
        {
            Leg(1, Dec(4, 15), TransactionType.Buy, 100m, 1000m),
            Leg(2, Dec(8, 0, 10), TransactionType.Sell, -40m, -400m)
        };

        var fit = OutsideDateBooking.FitsHolding(legs, Monday, TransactionType.StockIn, 100m, 1600m);

        fit.Fits.ShouldBeTrue();
        fit.Leg.ShouldNotBeNull();
        fit.Leg.Cost.ShouldBe(1600m);
        fit.Plan.ShouldNotBeNull();
        fit.Plan.Restatements.Select(row => (row.Leg.TransactionId, row.CostBefore, row.CostAfter))
            .ShouldBe([(2, -400m, -520m)]);
        fit.Plan.After.ShouldBe(new HoldingFigure(160m, 2080m));
    }

    [Test]
    public void ALegBeforeASplit_DoesNotFit()
    {
        var legs = new[]
        {
            Leg(1, Dec(1, 9), TransactionType.Buy, 100m, 1000m),
            Leg(2, Dec(8, 0, 5), TransactionType.Split, 100m, 0m)
        };

        OutsideDateBooking.FitsHolding(legs, Monday, TransactionType.Buy, 10m, 100m).Fits.ShouldBeFalse();
    }

    [Test]
    public void AFaultBeforeThePlace_DoesNotFit()
    {
        var legs = new[] { Leg(1, Dec(5, 9), TransactionType.Sell, -10m, -100m) };

        OutsideDateBooking.FitsHolding(legs, Monday, TransactionType.Buy, 10m, 100m).Fits.ShouldBeFalse();
    }

    [Test]
    public void ASaleThatALaterSaleNeeds_DoesNotFit()
    {
        var legs = new[]
        {
            Leg(1, Dec(6, 9), TransactionType.Buy, 50m, 500m),
            Leg(2, Dec(8, 0, 10), TransactionType.Sell, -40m, -400m)
        };

        OutsideDateBooking.FitsHolding(legs, Monday, TransactionType.Sell, -20m, 0m).Fits.ShouldBeFalse();
    }

    [Test]
    public void ABuyWithNothingAfterIt_Fits()
    {
        var fit = OutsideDateBooking.FitsHolding([], Monday, TransactionType.Buy, 10m, 100m);

        fit.Fits.ShouldBeTrue();
        fit.Leg.ShouldNotBeNull();
        fit.Leg.TransactionId.ShouldBe(OutsideDateBooking.CandidateTransactionId);
    }
}
