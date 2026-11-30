using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Valuations;

/// <summary>
/// Closed-day valuations R4, R5 (and valuation-run R3 for a Custodial account): the first and the last day of an
/// Account for a run through a date. The dates are those of closed-day-valuations §1.1.
/// </summary>
public class ValuationDaysTests
{
    private static readonly DateOnly March31 = new(2026, 3, 31);
    private static readonly DateOnly April8 = new(2026, 4, 8);

    /// <summary>E1 was created on the platform on Thursday 5 March 2026; H1 is booked at 01:00 on Monday 2 March.</summary>
    private static readonly DateTimeOffset E1Created = new(2026, 3, 5, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset H1 = new(2026, 3, 2, 1, 0, 0, TimeSpan.Zero);

    [Test]
    public void FirstDay_OfAnExternalAccount_IsTheDayOfItsEarliestTransaction_WhenThatIsBeforeItWasCreated()
    {
        ValuationRules.FirstDay(CustodyMode.External, E1Created, H1).ShouldBe(new DateOnly(2026, 3, 2));
    }

    [Test]
    public void FirstDay_OfAnExternalAccount_IsTheDayItWasCreated_WithNoTransaction_OrWithLaterOnes()
    {
        ValuationRules.FirstDay(CustodyMode.External, E1Created, null).ShouldBe(new DateOnly(2026, 3, 5));
        ValuationRules.FirstDay(CustodyMode.External, E1Created, H1.AddDays(10)).ShouldBe(new DateOnly(2026, 3, 5));
    }

    [Test]
    public void FirstDay_IsAUtcDay()
    {
        // 09:30 on Tuesday 3 March in Auckland is 20:30 UTC on Monday 2 March.
        var booked = new DateTimeOffset(2026, 3, 3, 9, 30, 0, TimeSpan.FromHours(13));

        ValuationRules.FirstDay(CustodyMode.External, E1Created, booked).ShouldBe(new DateOnly(2026, 3, 2));
    }

    [Test]
    public void FirstDay_OfACustodialAccount_IsTheDayItWasCreated_WhateverItsLedger()
    {
        ValuationRules.FirstDay(CustodyMode.Custodial, E1Created, H1).ShouldBe(new DateOnly(2026, 3, 5));
    }

    [Test]
    public void LastDay_OfAnOpenExternalAccount_IsTheEarlierOfTheThroughDateAndTheCloseDate()
    {
        External(AccountStatus.Open, April8, March31).ShouldBe(March31);
        External(AccountStatus.Open, new DateOnly(2026, 3, 20), March31).ShouldBe(new DateOnly(2026, 3, 20));
        External(AccountStatus.Open, March31, March31).ShouldBe(March31);
    }

    [Test]
    public void LastDay_OfAnExternalAccount_WithNoCloseDate_IsNone()
    {
        External(AccountStatus.Open, April8, null).ShouldBeNull();
        External(AccountStatus.Closed, April8, null, latestBookedAt: H1).ShouldBeNull();
    }

    [Test]
    public void LastDay_OfAClosedExternalAccount_IsTheDayOfItsLatestTransaction()
    {
        // Example 3: E3 holds money from 12 January; its CloseOut is booked on 16 March, the day it is closed.
        var closeOut = new DateTimeOffset(2026, 3, 16, 1, 0, 0, TimeSpan.Zero);

        External(AccountStatus.Closed, April8, March31, new DateOnly(2026, 1, 12), closeOut).ShouldBe(new DateOnly(2026, 3, 16));
        External(AccountStatus.Closed, new DateOnly(2026, 3, 10), March31, new DateOnly(2026, 1, 12), closeOut)
            .ShouldBe(new DateOnly(2026, 3, 10));
        External(AccountStatus.Closed, April8, new DateOnly(2026, 3, 1), new DateOnly(2026, 1, 12), closeOut)
            .ShouldBe(new DateOnly(2026, 3, 1));
    }

    [Test]
    public void LastDay_OfAClosedExternalAccount_WithNoTransaction_IsItsFirstDay()
    {
        External(AccountStatus.Closed, April8, March31, new DateOnly(2026, 3, 5), null).ShouldBe(new DateOnly(2026, 3, 5));
    }

    [Test]
    public void LastDay_OfAnOpenCustodialAccount_IsTheThroughDate_AndTheCloseDateIsNotRead()
    {
        Custodial(AccountStatus.Open, April8, March31, null).ShouldBe(April8);
        Custodial(AccountStatus.Open, April8, null, null).ShouldBe(April8);
    }

    [Test]
    public void LastDay_OfAClosedCustodialAccount_IsTheEarlierOfTheThroughDateAndTheDayItsClosureCompleted()
    {
        var completed = new DateTimeOffset(2026, 3, 16, 10, 0, 0, TimeSpan.Zero);

        Custodial(AccountStatus.Closed, April8, null, completed).ShouldBe(new DateOnly(2026, 3, 16));
        Custodial(AccountStatus.Closed, new DateOnly(2026, 3, 10), null, completed).ShouldBe(new DateOnly(2026, 3, 10));
        Custodial(AccountStatus.Closed, April8, null, null).ShouldBe(April8);
    }

    private static DateOnly? External(
        AccountStatus status,
        DateOnly throughDate,
        DateOnly? closedThrough,
        DateOnly? firstDay = null,
        DateTimeOffset? latestBookedAt = null) =>
        ValuationRules.LastDay(
            CustodyMode.External, status, throughDate, closedThrough, null, firstDay ?? new DateOnly(2026, 3, 2), latestBookedAt);

    private static DateOnly? Custodial(
        AccountStatus status, DateOnly throughDate, DateOnly? closedThrough, DateTimeOffset? closureCompletedAt) =>
        ValuationRules.LastDay(
            CustodyMode.Custodial, status, throughDate, closedThrough, closureCompletedAt, new DateOnly(2026, 3, 5), H1);
}
