using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Orders;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Orders;

/// <summary>Trade-confirmation R4: the events an order raises when one of its fills is posted or broken.</summary>
public class OrderFillEventsTests
{
    private const int TenantId = 7;
    private const int ScheduleId = 9;
    private static readonly DateTimeOffset At = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 10);
    private static readonly OrderFeeTerms Fees = Terms();

    [Test]
    public void PostingAFill_RaisesOrderFillPosted_WithTheTwoPublicIds()
    {
        var order = Working();
        var fill = Fill(order, 4m);

        Post(order, fill);

        var raised = order.DomainEvents.OfType<OrderFillPosted>().ShouldHaveSingleItem();
        (raised.TenantId, raised.OrderId, raised.FillId, raised.OccurredAt)
            .ShouldBe((TenantId, order.PublicId, fill.PublicId, At.AddMinutes(3)));
    }

    [Test]
    public void PostingTwoFills_RaisesOneEventPerFill()
    {
        var order = Working();
        var first = Fill(order, 4m, reportId: 4);
        var second = Fill(order, 6m, reportId: 5);

        Post(order, first);
        Post(order, second);

        order.DomainEvents.OfType<OrderFillPosted>().Select(raised => raised.FillId).ShouldBe([first.PublicId, second.PublicId]);
    }

    [Test]
    public void AddingAFill_RaisesNothing()
    {
        var order = Working();

        Fill(order, 4m);

        order.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void BreakingAPostedFill_Reversed_RaisesOrderFillBroken()
    {
        var order = Working();
        var fill = Fill(order, 4m);
        var fee = Post(order, fill);
        order.ClearDomainEvents();

        order.BreakFill(fill, 90, "Broken by the exchange", At.AddDays(1), FillBreakOutcome.Reversed, Fees, fee, reversalTransactionId: 500);

        var raised = order.DomainEvents.OfType<OrderFillBroken>().ShouldHaveSingleItem();
        (raised.TenantId, raised.OrderId, raised.FillId, raised.OccurredAt)
            .ShouldBe((TenantId, order.PublicId, fill.PublicId, At.AddDays(1)));
        order.DomainEvents.OfType<OrderFillPosted>().ShouldBeEmpty();
    }

    [Test]
    public void BreakingAPostedFill_NotApplied_RaisesOrderFillBroken()
    {
        var order = Working();
        var fill = Fill(order, 4m);
        Post(order, fill);
        order.ClearDomainEvents();

        order.BreakFill(fill, 90, null, At.AddDays(1), FillBreakOutcome.NotApplied, Fees,
            holdReason: FillBreakHoldReason.LaterActivity);

        order.DomainEvents.OfType<OrderFillBroken>().ShouldHaveSingleItem().FillId.ShouldBe(fill.PublicId);
    }

    [Test]
    public void BreakingAPendingFill_RaisesNothing()
    {
        var order = Working();
        var fill = Fill(order, 4m);

        order.BreakFill(fill, 90, null, At.AddDays(1), FillBreakOutcome.NotPosted, Fees);

        order.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void ATryOfABreak_AndAResolutionByHand_RaiseNothing()
    {
        var order = Working();
        var tried = Fill(order, 4m, reportId: 4);
        var resolved = Fill(order, 6m, reportId: 5);
        var fee = Post(order, tried);
        Post(order, resolved);
        order.BreakFill(tried, 90, null, At.AddDays(1), FillBreakOutcome.NotApplied, Fees,
            holdReason: FillBreakHoldReason.PeriodClosed);
        order.BreakFill(resolved, 91, null, At.AddDays(1), FillBreakOutcome.NotApplied, Fees,
            holdReason: FillBreakHoldReason.LaterActivity);
        order.ClearDomainEvents();

        order.RetryBrokenFill(tried, FillBreakOutcome.Reversed, Fees, fee, reversalTransactionId: 501);
        resolved.ResolveBreak(3, "Corrected by hand.", At.AddDays(2));

        order.DomainEvents.ShouldBeEmpty();
    }

    private static Order Working()
    {
        var order = Order.Place(TenantId, 3, 11, OrderSide.Buy, 10m, "USD", 110m, Day, Fees, "simulator", null, 21, At);
        order.RecordAttempt(At.AddMinutes(1));
        order.Accept("w-O1", At.AddMinutes(1));
        return order;
    }

    private static OrderFill Fill(Order order, decimal quantity, decimal price = 100.12m, long reportId = 4) =>
        order.AddFill(reportId, quantity, price, Day, Day.AddDays(2), "SIM-CN-0007", At.AddMinutes(2), Fees);

    private static decimal Post(Order order, OrderFill fill)
    {
        var gross = decimal.Round(fill.Quantity * fill.Price, 4, MidpointRounding.AwayFromZero);
        var fee = order.FeeOfFill(gross, Fees);
        fill.MarkPosted(100 + (int)fill.ExecutionReportId, -gross - fee, At.AddMinutes(3));
        order.RecordPostedFill(fill, gross, fee, Fees);
        return fee;
    }

    private static OrderFeeTerms Terms()
    {
        var schedule = TradeFeeSchedule.Create(
            TenantId, Currency.Create("USD", "US Dollar", 2), new DateOnly(2026, 11, 1), 5m, null, [new FeeBand(0m, 0.5m)],
            new DateOnly(2026, 10, 15));
        schedule.Id = ScheduleId;
        return new OrderFeeTerms(schedule, 2);
    }
}
