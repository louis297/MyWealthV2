using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>
/// The worked examples of ledger-check §1.1, as written. The internal Transaction id is the row number in the order of
/// writing. Every instant is 01:00 UTC on its day, and the cash legs of example 3 are at 02:00.
/// </summary>
internal static class LedgerExamples
{
    internal static DateTimeOffset At(int month, int day, int hour = 1) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);

    internal static HoldingLeg Leg(
        int id, DateTimeOffset bookedAt, TransactionType type, decimal quantity, decimal cost, bool reversed = false) =>
        new(id, PublicId(id), bookedAt, type, reversed, quantity, cost);

    internal static Guid PublicId(int id) => new($"00000000-0000-0000-0000-{id:D12}");

    /// <summary>Example 1: S1…S5 on E1 / AAA. S1 was reversed by S4 after S3 was written.</summary>
    internal static IReadOnlyList<HoldingLeg> Example1 =>
    [
        Leg(1, At(2, 2), TransactionType.StockIn, 100m, 1000m, reversed: true),
        Leg(2, At(2, 3), TransactionType.StockIn, 100m, 2000m),
        Leg(3, At(2, 4), TransactionType.StockOut, -100m, -1500m),
        Leg(4, At(2, 5), TransactionType.Reversal, -100m, -1000m),
        Leg(5, At(2, 6), TransactionType.StockIn, 10m, 100m)
    ];

    /// <summary>Example 2: B1…B7 on E2 / BBB, in the order of writing. B3 is dated before B2; B5 is reversed by B6.</summary>
    internal static IReadOnlyList<HoldingLeg> Example2 =>
    [
        Leg(1, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(2, At(3, 10), TransactionType.Sell, -40m, -400m),
        Leg(3, At(3, 5), TransactionType.Buy, 100m, 1600m),
        Leg(4, At(3, 20), TransactionType.Split, 160m, 0m),
        Leg(5, At(3, 24), TransactionType.StockIn, 30m, 300m, reversed: true),
        Leg(6, At(3, 30), TransactionType.Reversal, -30m, -300m),
        Leg(7, At(3, 27), TransactionType.Sell, -90m, -618.75m)
    ];

    /// <summary>Example 3: C1 and C2 on E3 / CCC. C2 is dated before the StockIn that funds it.</summary>
    internal static IReadOnlyList<HoldingLeg> Example3 =>
    [
        Leg(1, At(6, 10), TransactionType.StockIn, 50m, 500m),
        Leg(2, At(6, 1), TransactionType.StockOut, -20m, -200m)
    ];
}
