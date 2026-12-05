using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>
/// The worked example of account-performance §1.1: one Custodial account in NZD, created on Wednesday 1 April 2026 and
/// valued through Tuesday 5 May 2026, with the stored totals and the legs of T1 to T8 as the read gives them.
/// </summary>
internal static class PerformanceExample
{
    public static readonly Guid T1 = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid T2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid T3 = Guid.Parse("00000000-0000-0000-0000-000000000003");
    public static readonly Guid T4 = Guid.Parse("00000000-0000-0000-0000-000000000004");
    public static readonly Guid T5 = Guid.Parse("00000000-0000-0000-0000-000000000005");
    public static readonly Guid T6 = Guid.Parse("00000000-0000-0000-0000-000000000006");
    public static readonly Guid T7 = Guid.Parse("00000000-0000-0000-0000-000000000007");
    public static readonly Guid T8 = Guid.Parse("00000000-0000-0000-0000-000000000008");
    public static readonly Guid Bbb = Guid.Parse("00000000-0000-0000-0000-0000000000bb");

    public static DateOnly Apr(int day) => new(2026, 4, day);

    public static DateOnly May(int day) => new(2026, 5, day);

    private static readonly Dictionary<DateOnly, (decimal Total, bool Complete)> Stored = Build();

    public static readonly IReadOnlyList<ReturnFlow> Flows =
    [
        Leg(Apr(3), 10, LegEffect.Flow, 100_000.00m, T1, TransactionType.TransferIn),
        Leg(Apr(6), 10, LegEffect.TradeFee, -150.00m, T2, TransactionType.Buy),
        Leg(Apr(8), 10, LegEffect.Flow, 5_000.00m, T3, TransactionType.TransferIn),
        Leg(Apr(9), 10, LegEffect.Flow, -5_000.00m, T4, TransactionType.Reversal),
        Leg(Apr(10), 10, LegEffect.Flow, 25_500.00m, T5, TransactionType.StockIn) with
        {
            InstrumentId = Bbb, Quantity = 100m, ValuedFrom = ReturnFlowSource.StoredValuation
        },
        Leg(Apr(20), 10, LegEffect.Flow, -10_000.00m, T6, TransactionType.TransferOut),
        Leg(Apr(23), 10, LegEffect.Income, 400.00m, T7, TransactionType.Dividend),
        Leg(Apr(23), 10, LegEffect.WithholdingTax, -132.00m, T7, TransactionType.Dividend),
        Leg(May(2), 3, LegEffect.AdvisoryFee, -66.20m, T8, TransactionType.Fee)
    ];

    public static ReturnFlow Leg(DateOnly day, int hour, LegEffect effect, decimal? amount, Guid transactionId, TransactionType type) =>
        new(day, effect, amount)
        {
            BookedAt = new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero),
            TransactionId = transactionId,
            Type = type
        };

    public static IReadOnlyList<ReturnDay> Days(DateOnly from, DateOnly to)
    {
        var days = new List<ReturnDay>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var (total, complete) = Stored[day];
            days.Add(new ReturnDay(day, total, complete));
        }

        return days;
    }

    /// <summary>The total of the opening day, the day before <paramref name="from"/>; 0 before the first day (R4).</summary>
    public static (decimal Value, bool Complete) Opening(DateOnly from) =>
        Stored.TryGetValue(from.AddDays(-1), out var row) ? row : (0m, true);

    public static AccountReturn Compute(DateOnly from, DateOnly to, IReadOnlyList<ReturnFlow>? flows = null)
    {
        var (value, complete) = Opening(from);
        return AccountReturn.Compute(value, complete, Days(from, to), flows ?? Flows);
    }

    private static Dictionary<DateOnly, (decimal, bool)> Build()
    {
        var rows = new Dictionary<DateOnly, (decimal, bool)>
        {
            [Apr(1)] = (0.00m, true),
            [Apr(2)] = (0.00m, true),
            [Apr(3)] = (100_000.00m, true),
            [Apr(4)] = (100_000.00m, true),
            [Apr(5)] = (100_000.00m, true),
            [Apr(6)] = (100_250.00m, true),
            [Apr(7)] = (100_850.00m, true),
            [Apr(8)] = (105_450.00m, true),
            [Apr(9)] = (101_050.00m, true),
            [Apr(10)] = (126_550.00m, true),
            [Apr(11)] = (126_550.00m, true),
            [Apr(12)] = (126_550.00m, true),
            [Apr(13)] = (127_290.00m, true),
            [Apr(14)] = (127_242.00m, true),
            [Apr(15)] = (127_642.00m, true),
            [Apr(16)] = (127_842.00m, true),
            [Apr(17)] = (128_042.00m, true),
            [Apr(18)] = (102_050.00m, false),
            [Apr(19)] = (102_050.00m, false),
            [Apr(20)] = (92_250.00m, false),
            [Apr(21)] = (117_478.00m, true),
            [Apr(22)] = (117_850.00m, true),
            [Apr(23)] = (117_890.00m, true),
            [Apr(24)] = (118_414.00m, true),
            [Apr(25)] = (118_414.00m, true),
            [Apr(26)] = (118_414.00m, true),
            [Apr(27)] = (118_987.00m, true),
            [Apr(28)] = (118_787.00m, true),
            [Apr(29)] = (119_360.00m, true),
            [Apr(30)] = (119_560.00m, true),
            [May(1)] = (119_933.00m, true),
            [May(2)] = (119_866.80m, true),
            [May(3)] = (119_866.80m, true),
            [May(4)] = (120_395.80m, true),
            [May(5)] = (120_369.80m, true)
        };
        return rows;
    }
}
