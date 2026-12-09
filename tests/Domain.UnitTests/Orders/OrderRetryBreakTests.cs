using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Orders;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Orders;

/// <summary>Broken-trade-retry R4, R8, R9, R11 (§5): a break held with <c>PeriodClosed</c> tried again.</summary>
public class OrderRetryBreakTests
{
    private const int TenantId = 7;
    private const int ScheduleId = 9;
    private static readonly DateTimeOffset At = new(2026, 11, 23, 2, 10, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 11, 23);
    private static readonly OrderFeeTerms Fees = Terms();

    [Test]
    public void RetryBreak_FromPeriodClosed_ToReversed_KeepsTheBreakOfTheReport()
    {
        var (_, fill) = Held(FillBreakHoldReason.PeriodClosed);

        fill.RetryBreak(FillBreakOutcome.Reversed, reversalTransactionId: 500);

        (fill.Status, fill.BreakOutcome, fill.BreakHoldReason, fill.ReversalTransactionId).ShouldBe((
            OrderFillStatus.Broken, (FillBreakOutcome?)FillBreakOutcome.Reversed, (FillBreakHoldReason?)null, (int?)500));
        (fill.BrokenAt, fill.BreakReportId, fill.BreakReason).ShouldBe(((DateTimeOffset?)At, (long?)90, "Broken by the exchange"));
    }

    [TestCase(FillBreakHoldReason.AccountClosed)]
    [TestCase(FillBreakHoldReason.LaterActivity)]
    [TestCase(FillBreakHoldReason.InsufficientCash)]
    public void RetryBreak_FromPeriodClosed_ToAnotherHoldReason(FillBreakHoldReason reason)
    {
        var (_, fill) = Held(FillBreakHoldReason.PeriodClosed);

        fill.RetryBreak(FillBreakOutcome.NotApplied, holdReason: reason);

        (fill.BreakOutcome, fill.BreakHoldReason, fill.ReversalTransactionId).ShouldBe((
            (FillBreakOutcome?)FillBreakOutcome.NotApplied, (FillBreakHoldReason?)reason, (int?)null));
        (fill.BrokenAt, fill.BreakReportId).ShouldBe(((DateTimeOffset?)At, (long?)90));
    }

    [Test]
    public void RetryBreak_OfAFillWithNoBreakThatWaits_IsRefusedWithTheMessageOfR4()
    {
        var order = Working();
        var notBroken = Fill(order, 4m);
        Post(order, notBroken);
        Should.Throw<OrderStatusException>(() => notBroken.RetryBreak(FillBreakOutcome.Reversed, 500))
            .Message.ShouldBe("This trade has no break that waits for a decision.");

        var (_, reversed) = Broken(FillBreakOutcome.Reversed);
        Should.Throw<OrderStatusException>(() => reversed.RetryBreak(FillBreakOutcome.Reversed, 501))
            .Message.ShouldBe(OrderFill.NoBreakWaitsMessage);

        var other = Working();
        var pending = Fill(other, 4m);
        other.BreakFill(pending, 90, null, At, FillBreakOutcome.NotPosted, Fees);
        Should.Throw<OrderStatusException>(() => pending.RetryBreak(FillBreakOutcome.Reversed, 501))
            .Message.ShouldBe(OrderFill.NoBreakWaitsMessage);

        var (_, resolved) = Held(FillBreakHoldReason.PeriodClosed);
        resolved.ResolveBreak(22, "Corrected", At);
        Should.Throw<OrderStatusException>(() => resolved.RetryBreak(FillBreakOutcome.Reversed, 501))
            .Message.ShouldBe(OrderFill.NoBreakWaitsMessage);
    }

    [TestCase(FillBreakHoldReason.AccountClosed)]
    [TestCase(FillBreakHoldReason.LaterActivity)]
    [TestCase(FillBreakHoldReason.InsufficientCash)]
    public void RetryBreak_OfABreakHeldForAnotherReason_IsRefusedWithTheSecondMessageOfR4(FillBreakHoldReason reason)
    {
        var (_, fill) = Held(reason);

        Should.Throw<OrderStatusException>(() => fill.RetryBreak(FillBreakOutcome.Reversed, 500))
            .Message.ShouldBe("Only a trade that was held because its period was closed can be tried again.");
        fill.BreakHoldReason.ShouldBe(reason);
    }

    [Test]
    public void RetryBreak_OnlyWithTheRightOutcome()
    {
        var (_, fill) = Held(FillBreakHoldReason.PeriodClosed);

        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.Reversed));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.Reversed, 500, FillBreakHoldReason.LaterActivity));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.NotApplied, holdReason: FillBreakHoldReason.PeriodClosed));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.NotApplied));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.NotApplied, 500, FillBreakHoldReason.LaterActivity));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.NotPosted));
        Should.Throw<DomainException>(() => fill.RetryBreak(FillBreakOutcome.ResolvedByHand));
        (fill.BreakOutcome, fill.BreakHoldReason).ShouldBe(((FillBreakOutcome?)FillBreakOutcome.NotApplied, (FillBreakHoldReason?)FillBreakHoldReason.PeriodClosed));
    }

    [Test]
    public void RetryBrokenFill_ToReversed_TakesTheGrossAndTheFeeOut_AndWorksOutTheReservationOfALiveOrder()
    {
        var order = Working();
        var reservedBefore = order.ReservedCash;
        var fill = Fill(order, 4m);
        var fee = Post(order, fill);
        order.BreakFill(fill, 90, null, At, FillBreakOutcome.NotApplied, Fees, holdReason: FillBreakHoldReason.PeriodClosed);
        var (status, filled) = (order.Status, order.FilledQuantity);

        order.RetryBrokenFill(fill, FillBreakOutcome.Reversed, Fees, fee, reversalTransactionId: 500);

        (order.Status, order.FilledQuantity).ShouldBe((status, filled));
        (order.PostedGross, order.FeeCharged).ShouldBe((0m, 0m));
        order.ReservedCash.ShouldBe(reservedBefore);
        fill.BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
    }

    [Test]
    public void RetryBrokenFill_ToReversed_OfAnEndedOrder_KeepsItsStatus()
    {
        var order = Working();
        var fill = Fill(order, 10m);
        var fee = Post(order, fill);
        order.BreakFill(fill, 90, null, At, FillBreakOutcome.NotApplied, Fees, holdReason: FillBreakHoldReason.PeriodClosed);
        order.Status.ShouldBe(OrderStatus.Cancelled);

        order.RetryBrokenFill(fill, FillBreakOutcome.Reversed, Fees, fee, reversalTransactionId: 500);

        (order.Status, order.CloseReason, order.FilledQuantity, order.PostedGross, order.FeeCharged, order.ReservedCash)
            .ShouldBe((OrderStatus.Cancelled, Order.TradeBrokenReason, 0m, 0m, 0m, 0m));
    }

    [Test]
    public void RetryBrokenFill_ToAHeldReason_ChangesNothingOnTheOrder()
    {
        var order = Working();
        var fill = Fill(order, 4m);
        var fee = Post(order, fill);
        order.BreakFill(fill, 90, null, At, FillBreakOutcome.NotApplied, Fees, holdReason: FillBreakHoldReason.PeriodClosed);
        var before = (order.Status, order.FilledQuantity, order.PostedGross, order.FeeCharged, order.ReservedCash);

        order.RetryBrokenFill(fill, FillBreakOutcome.NotApplied, Fees, fee, holdReason: FillBreakHoldReason.LaterActivity);

        (order.Status, order.FilledQuantity, order.PostedGross, order.FeeCharged, order.ReservedCash).ShouldBe(before);
        fill.BreakHoldReason.ShouldBe(FillBreakHoldReason.LaterActivity);
    }

    [Test]
    public void RetryBrokenFill_OfAFillOfAnotherOrder_IsRefused()
    {
        var order = Working();
        var (_, fill) = Held(FillBreakHoldReason.PeriodClosed);

        Should.Throw<DomainException>(() => order.RetryBrokenFill(fill, FillBreakOutcome.Reversed, Fees, 0m, 500));
    }

    private static (Order Order, OrderFill Fill) Held(FillBreakHoldReason reason)
    {
        var order = Working();
        var fill = Fill(order, 4m);
        Post(order, fill);
        order.BreakFill(fill, 90, "Broken by the exchange", At, FillBreakOutcome.NotApplied, Fees, holdReason: reason);
        return (order, fill);
    }

    private static (Order Order, OrderFill Fill) Broken(FillBreakOutcome outcome)
    {
        var order = Working();
        var fill = Fill(order, 4m);
        var fee = Post(order, fill);
        order.BreakFill(fill, 90, null, At, outcome, Fees, fee, reversalTransactionId: 400);
        return (order, fill);
    }

    private static OrderFeeTerms Terms()
    {
        var schedule = TradeFeeSchedule.Create(
            TenantId, Currency.Create("USD", "US Dollar", 2), new DateOnly(2026, 11, 1), 5m, null, [new FeeBand(0m, 0.5m)],
            new DateOnly(2026, 10, 15));
        schedule.Id = ScheduleId;
        return new OrderFeeTerms(schedule, 2);
    }

    private static Order Working()
    {
        var order = Order.Place(TenantId, 3, 11, OrderSide.Buy, 10m, "USD", 100m, Day, Fees, "simulator", null, 21, At);
        order.RecordAttempt(At.AddMinutes(1));
        order.Accept("w-O1", At.AddMinutes(1));
        return order;
    }

    private static OrderFill Fill(Order order, decimal quantity, decimal price = 100.12m, long reportId = 4) =>
        order.AddFill(reportId, quantity, price, Day, Day.AddDays(2), "CN-1", At.AddMinutes(2), Fees);

    private static decimal Post(Order order, OrderFill fill)
    {
        var gross = decimal.Round(fill.Quantity * fill.Price, 4, MidpointRounding.AwayFromZero);
        var fee = order.FeeOfFill(gross, Fees);
        fill.MarkPosted(100 + (int)fill.ExecutionReportId, -gross - fee, At.AddMinutes(3));
        order.RecordPostedFill(fill, gross, fee, Fees);
        return fee;
    }
}
