using System.Globalization;
using MyWealthV2.Application.Reports;
using NUnit.Framework;
using Shouldly;
using MyWealthV2.Application.Reports.CustomerTransactions;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTransactions;

public class CustomerTransactionsRowsTests
{
    /// <summary>Report-schedule-period R12: <c>to</c> is the last day of the report, in UTC days.</summary>
    [Test]
    public void Select_IncludesEveryUtcDayFromFromThroughTo()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 3);
        var rows = new[]
        {
            Row(1, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), memo: "start"),
            Row(2, new DateTimeOffset(2026, 1, 2, 23, 59, 59, TimeSpan.Zero), memo: "end-of-second"),
            Row(3, new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero), memo: "to-day"),
            Row(6, new DateTimeOffset(2026, 1, 3, 23, 59, 59, TimeSpan.Zero).AddTicks(9_999_999), memo: "last-tick-of-to"),
            Row(7, new DateTimeOffset(2026, 1, 4, 0, 0, 0, TimeSpan.Zero), memo: "day-after-to"),
            Row(4, new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.FromHours(13)), memo: "previous-utc-day"),
            Row(5, new DateTimeOffset(2025, 12, 31, 23, 59, 59, TimeSpan.Zero), memo: "before")
        };

        var selected = CustomerTransactionsRows.Select(rows, from, to, includeClosedAccounts: false);

        selected.Select(row => row.Memo).ShouldBe(["start", "end-of-second", "to-day", "last-tick-of-to"]);
    }

    /// <summary>Report-schedule-period §1.1, example 4: one Transaction booked at 2026-12-31T02:00:00Z.</summary>
    [TestCase("2026-12-01", "2026-12-31", true)]
    [TestCase("2026-12-31", "2026-12-31", true)]
    [TestCase("2026-12-01", "2027-01-01", true)]
    [TestCase("2027-01-01", "2027-01-01", false)]
    [TestCase("2026-12-01", "2026-12-30", false)]
    public void Select_Example4_ToIsTheLastDayReported(string from, string to, bool listed)
    {
        var rows = new[] { Row(1, new DateTimeOffset(2026, 12, 31, 2, 0, 0, TimeSpan.Zero), memo: "booked") };

        var selected = CustomerTransactionsRows.Select(
            rows, DateOnly.Parse(from, CultureInfo.InvariantCulture), DateOnly.Parse(to, CultureInfo.InvariantCulture), includeClosedAccounts: false);

        selected.Count.ShouldBe(listed ? 1 : 0);
    }

    [Test]
    public void Select_OmitsClosedAccountsUnlessRequested()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 3);
        var booked = new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero);
        var rows = new[]
        {
            Row(1, booked, memo: "open"),
            Row(2, booked, accountClosed: true, memo: "closed")
        };

        CustomerTransactionsRows.Select(rows, from, to, includeClosedAccounts: false)
            .Select(row => row.Memo)
            .ShouldBe(["open"]);
        CustomerTransactionsRows.Select(rows, from, to, includeClosedAccounts: true)
            .Select(row => row.Memo)
            .ShouldBe(["open", "closed"]);
    }

    [Test]
    public void Select_PlacesReversalImmediatelyAfterItsOriginal()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 2, 1);
        var rows = new[]
        {
            Row(2, At(2026, 1, 20), originalTransactionId: 1, memo: "reversal-of-in-range"),
            Row(1, At(2026, 1, 2), memo: "original"),
            Row(4, At(2026, 1, 15), originalTransactionId: 99, memo: "orphan-reversal"),
            Row(5, At(2026, 1, 10), memo: "middle"),
            Row(99, At(2025, 12, 1), memo: "outside-original")
        };

        var selected = CustomerTransactionsRows.Select(rows, from, to, includeClosedAccounts: false);

        selected.Select(row => row.Memo).ShouldBe([
            "original",
            "reversal-of-in-range",
            "middle",
            "orphan-reversal"
        ]);
    }

    [Test]
    public void Select_PairsEachReversalRowWithTheOriginalRowOnTheSameAccount()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 2, 1);
        var rows = new[]
        {
            Row(1, At(2026, 1, 2), memo: "original-a", accountId: 10),
            Row(1, At(2026, 1, 2), memo: "original-b", accountId: 20),
            Row(2, At(2026, 1, 5), originalTransactionId: 1, memo: "reversal-b", accountId: 20),
            Row(2, At(2026, 1, 5), originalTransactionId: 1, memo: "reversal-a", accountId: 10)
        };

        var selected = CustomerTransactionsRows.Select(rows, from, to, includeClosedAccounts: false);

        selected.Select(row => row.Memo).ShouldBe([
            "original-a",
            "reversal-a",
            "original-b",
            "reversal-b"
        ]);
    }

    private static DateTimeOffset At(int year, int month, int day) =>
        new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static CustomerTransactionSource Row(
        int id,
        DateTimeOffset bookedAt,
        int? originalTransactionId = null,
        bool accountClosed = false,
        string? memo = null,
        int accountId = 1) =>
        new(id, originalTransactionId, bookedAt, accountClosed, "Cash", "TransferIn", memo, accountId, "External");
}
