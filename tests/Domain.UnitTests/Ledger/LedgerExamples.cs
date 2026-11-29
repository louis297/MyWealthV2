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
        int id,
        DateTimeOffset bookedAt,
        TransactionType type,
        decimal quantity,
        decimal cost,
        bool reversed = false,
        DateTimeOffset? pair = null) =>
        new(id, PublicId(id), bookedAt, type, reversed, quantity, cost, pair);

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

    /// <summary>Example 4 of ledger-replay §1.1: D1…D4 on E4 / DDD. D1 was reversed by D4 after D3 was written, so the
    /// legs sum to 0 / −450 and there is no <c>Holdings</c> row.</summary>
    internal static IReadOnlyList<HoldingLeg> Example4 =>
    [
        Leg(1, At(2, 2), TransactionType.StockIn, 100m, 1000m, reversed: true),
        Leg(2, At(2, 3), TransactionType.StockIn, 100m, 100m),
        Leg(3, At(2, 4), TransactionType.StockOut, -100m, -550m),
        Leg(4, At(2, 5), TransactionType.Reversal, -100m, -1000m)
    ];

    /// <summary>Example 5 of ledger-replay §1.1: example 2 after its repair (B2 −520, B7 −585), then B8, a Buy of 100 at
    /// 12.00 dated 22 March, written last.</summary>
    internal static IReadOnlyList<HoldingLeg> Example5 =>
    [
        Leg(1, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(2, At(3, 10), TransactionType.Sell, -40m, -520m),
        Leg(3, At(3, 5), TransactionType.Buy, 100m, 1600m),
        Leg(4, At(3, 20), TransactionType.Split, 160m, 0m),
        Leg(5, At(3, 24), TransactionType.StockIn, 30m, 300m, reversed: true),
        Leg(6, At(3, 30), TransactionType.Reversal, -30m, -300m),
        Leg(7, At(3, 27), TransactionType.Sell, -90m, -585m),
        Leg(8, At(3, 22), TransactionType.Buy, 100m, 1200m)
    ];

    /// <summary>Backdated-entries example 1: T2…T4 on F1 / EEE, then T5, a Buy of 100 at 16.00 dated 5 March, written
    /// last. The internal ids are the row numbers (T1 is cash only).</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedExample1 =>
    [
        Leg(2, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(3, At(3, 10), TransactionType.Sell, -40m, -400m),
        Leg(4, At(3, 27), TransactionType.Sell, -30m, -300m),
        Leg(5, At(3, 5), TransactionType.Buy, 100m, 1600m)
    ];

    /// <summary>Backdated-entries example 2: U2…U4 on F2 / FFF, then U5, a Sell of 50 dated 5 April, posted with the
    /// release of its own place (500).</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedExample2 =>
    [
        Leg(2, At(4, 2), TransactionType.Buy, 100m, 1000m),
        Leg(3, At(4, 10), TransactionType.Buy, 100m, 2000m),
        Leg(4, At(4, 20), TransactionType.Sell, -100m, -1500m),
        Leg(5, At(4, 5), TransactionType.Sell, -50m, -500m)
    ];

    /// <summary>Backdated-entries example 4: C1 and C2 of ledger-check example 3, then a StockIn of 20 at a cost of 300
    /// dated 31 May.</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedExample4 =>
    [
        Leg(1, At(6, 10), TransactionType.StockIn, 50m, 500m),
        Leg(2, At(6, 1), TransactionType.StockOut, -20m, -200m),
        Leg(3, At(5, 31), TransactionType.StockIn, 20m, 300m)
    ];

    /// <summary>Backdated-entries example 5: W1…W3 on F4 / HHH, then W4, a Split to 200 dated 10 June, which stores
    /// +100, the new total less the 100 of its place.</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedExample5 =>
    [
        Leg(1, At(6, 2), TransactionType.StockIn, 100m, 1000m),
        Leg(2, At(6, 20), TransactionType.StockIn, 50m, 900m),
        Leg(3, At(6, 25), TransactionType.StockOut, -30m, -380m),
        Leg(4, At(6, 10), TransactionType.Split, 100m, 0m)
    ];

    /// <summary>Backdated-entries example 6: example 1 after its replay (T3 −520, T4 −390), then T5 reversed by X1,
    /// booked on 29 November.</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedExample6 =>
    [
        Leg(2, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(3, At(3, 10), TransactionType.Sell, -40m, -520m),
        Leg(4, At(3, 27), TransactionType.Sell, -30m, -390m),
        Leg(5, At(3, 5), TransactionType.Buy, 100m, 1600m, reversed: true),
        Leg(6, At(11, 29), TransactionType.Reversal, -100m, -1600m)
    ];

    /// <summary>Backdated-entries §7: two Buys and a Sell that released 528.5714 from the row of 210 / 1,110, then a
    /// Sell of 100 dated between the two Buys, posted with the release of its place (1,000). The legs sum to a cost
    /// below 0.</summary>
    internal static IReadOnlyList<HoldingLeg> BackdatedSection7 =>
    [
        Leg(1, At(7, 1), TransactionType.Buy, 100m, 1000m),
        Leg(2, At(7, 3), TransactionType.Buy, 110m, 110m),
        Leg(3, At(7, 4), TransactionType.Sell, -100m, -528.5714m),
        Leg(4, At(7, 2), TransactionType.Sell, -100m, -1000m)
    ];

    /// <summary>Reverse-in-any-order example 1: P1…P3 on G1 / JJJ, in the order of their dates. <paramref name="p2Cost"/>
    /// is 2,000 as written, or 100 for the variant in which P3 stores −550.</summary>
    internal static IReadOnlyList<HoldingLeg> ReverseExample1(decimal p2Cost = 2000m) =>
    [
        Leg(1, At(2, 2), TransactionType.StockIn, 100m, 1000m),
        Leg(2, At(2, 3), TransactionType.StockIn, 100m, p2Cost),
        Leg(3, At(2, 4), TransactionType.StockOut, -100m, -(1000m + p2Cost) / 2m)
    ];

    /// <summary>Reverse-in-any-order example 2: A2…A5 on G2 / KKK (A1 is cash only).</summary>
    internal static IReadOnlyList<HoldingLeg> ReverseExample2 =>
    [
        Leg(2, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(3, At(3, 5), TransactionType.Buy, 100m, 1600m),
        Leg(4, At(3, 10), TransactionType.Sell, -40m, -520m),
        Leg(5, At(3, 27), TransactionType.Sell, -30m, -390m)
    ];

    /// <summary>Reverse-in-any-order example 3: V2…V4 on G3 / LLL (V1 and V5 are cash only).</summary>
    internal static IReadOnlyList<HoldingLeg> ReverseExample3 =>
    [
        Leg(2, At(5, 2), TransactionType.Buy, 100m, 1000m),
        Leg(3, At(5, 10), TransactionType.Sell, -100m, -1000m),
        Leg(4, At(5, 20), TransactionType.Buy, 200m, 2200m)
    ];

    /// <summary>Reverse-in-any-order example 4: W1…W4 on G4 / MMM. W2 is a split of <paramref name="stated"/> type to
    /// 200.</summary>
    internal static IReadOnlyList<HoldingLeg> ReverseExample4(TransactionType stated = TransactionType.Split) =>
    [
        Leg(1, At(6, 2), TransactionType.StockIn, 100m, 1000m),
        Leg(2, At(6, 10), stated, 100m, 0m),
        Leg(3, At(6, 20), TransactionType.StockIn, 50m, 900m),
        Leg(4, At(6, 25), TransactionType.StockOut, -30m, -228m)
    ];

    /// <summary>Reverse-in-any-order example 6: F1…F3 on C1 / NNN.SIM.</summary>
    internal static IReadOnlyList<HoldingLeg> ReverseExample6 =>
    [
        Leg(1, At(8, 3), TransactionType.Buy, 100m, 1000m),
        Leg(2, At(8, 4), TransactionType.Buy, 100m, 2000m),
        Leg(3, At(8, 5), TransactionType.Sell, -50m, -750m)
    ];

    /// <summary>Cost-on-a-past-day example 1: A1…A7 on L1 / PPP, in the order of their dates. A5 is reversed by A7 on
    /// 27 March, after A6; <paramref name="a6Cost"/> is −585 as the ledger replay of the reverse left it, or −612 as
    /// posted.</summary>
    internal static IReadOnlyList<HoldingLeg> CostExample1(decimal a6Cost = -585m) =>
    [
        Leg(1, At(3, 2), TransactionType.Buy, 100m, 1000m),
        Leg(2, At(3, 5), TransactionType.Buy, 100m, 1600m),
        Leg(3, At(3, 10), TransactionType.Sell, -40m, -520m),
        Leg(4, At(3, 16), TransactionType.Split, 160m, 0m),
        Leg(5, At(3, 18), TransactionType.StockIn, 30m, 300m, reversed: true, pair: At(3, 27)),
        Leg(6, At(3, 24), TransactionType.Sell, -90m, a6Cost),
        Leg(7, At(3, 27), TransactionType.Reversal, -30m, -300m, pair: At(3, 18))
    ];

    /// <summary>Cost-on-a-past-day example 3: F1…F3 and X1 on M1 / RRR.SIM, after the break of F1 restated F3 to
    /// −1,000.</summary>
    internal static IReadOnlyList<HoldingLeg> CostExample3 =>
    [
        Leg(1, At(8, 3), TransactionType.Buy, 100m, 1000m, reversed: true, pair: At(8, 6)),
        Leg(2, At(8, 4), TransactionType.Buy, 100m, 2000m),
        Leg(3, At(8, 5), TransactionType.Sell, -50m, -1000m),
        Leg(4, At(8, 6), TransactionType.Reversal, -100m, -1000m, pair: At(8, 3))
    ];

    /// <summary>The legs after <paramref name="transactionId"/> is reversed by a Reversal with the internal id
    /// <paramref name="reversalId"/>, booked on 29 November: its legs marked reversed and one opposite leg each.</summary>
    internal static IReadOnlyList<HoldingLeg> Reversed(IEnumerable<HoldingLeg> legs, int transactionId, int reversalId)
    {
        var all = legs.ToList();
        var original = all.Where(leg => leg.TransactionId == transactionId).ToList();
        return all
            .Select(leg => leg.TransactionId == transactionId ? leg with { Reversed = true } : leg)
            .Concat(original.Select(leg => Leg(reversalId, At(11, 29), TransactionType.Reversal, -leg.Quantity, -leg.Cost)))
            .ToList();
    }

    /// <summary>The legs with the cost of each restated leg replaced, as a ledger replay leaves them.</summary>
    internal static IReadOnlyList<HoldingLeg> Restated(IEnumerable<HoldingLeg> legs, IEnumerable<LegRestatement> restatements)
    {
        var costs = restatements.ToDictionary(row => row.Leg.TransactionId, row => row.CostAfter);
        return legs
            .Select(leg => costs.TryGetValue(leg.TransactionId, out var cost) ? leg with { Cost = cost } : leg)
            .ToList();
    }
}
