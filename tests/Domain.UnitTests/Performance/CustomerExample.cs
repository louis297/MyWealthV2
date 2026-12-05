using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>
/// The worked example of customer-performance §1.1 on the folded inputs: one Customer of a Tenant in NZD with N1 (NZD)
/// and U1 (USD), the folded value of each day from Monday 15 June to Sunday 5 July 2026 (29 and 30 June incomplete:
/// the USD row is too old) and each leg at its value in NZD.
/// </summary>
internal static class CustomerExample
{
    public static readonly Guid N1 = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    public static readonly Guid U1 = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    public static readonly Guid T1 = Guid.Parse("00000000-0000-0000-0000-000000000011");
    public static readonly Guid T2 = Guid.Parse("00000000-0000-0000-0000-000000000012");
    public static readonly Guid T3 = Guid.Parse("00000000-0000-0000-0000-000000000013");
    public static readonly Guid T4 = Guid.Parse("00000000-0000-0000-0000-000000000014");
    public static readonly Guid T5 = Guid.Parse("00000000-0000-0000-0000-000000000015");
    public static readonly Guid T6 = Guid.Parse("00000000-0000-0000-0000-000000000016");
    public static readonly Guid T7 = Guid.Parse("00000000-0000-0000-0000-000000000017");
    public static readonly Guid T8 = Guid.Parse("00000000-0000-0000-0000-000000000018");

    public static DateOnly Jun(int day) => new(2026, 6, day);

    public static DateOnly Jul(int day) => new(2026, 7, day);

    /// <summary>The value of each day (R6) and whether it is complete (R7).</summary>
    public static readonly IReadOnlyDictionary<DateOnly, (decimal Value, bool Complete)> Folded = new Dictionary<DateOnly, (decimal, bool)>
    {
        [Jun(15)] = (60_000.00m, true),
        [Jun(16)] = (59_970.00m, true),
        [Jun(17)] = (60_170.00m, true),
        [Jun(18)] = (60_029.20m, true),
        [Jun(19)] = (60_261.25m, true),
        [Jun(20)] = (60_261.25m, true),
        [Jun(21)] = (60_261.25m, true),
        [Jun(22)] = (63_957.00m, true),
        [Jun(23)] = (63_603.60m, true),
        [Jun(24)] = (64_167.40m, true),
        [Jun(25)] = (64_354.00m, true),
        [Jun(26)] = (64_110.70m, true),
        [Jun(27)] = (64_110.70m, true),
        [Jun(28)] = (64_110.70m, true),
        [Jun(29)] = (38_470.00m, false),
        [Jun(30)] = (38_670.00m, false),
        [Jul(1)] = (59_824.00m, true),
        [Jul(2)] = (59_451.64m, true),
        [Jul(3)] = (59_961.58m, true),
        [Jul(4)] = (59_961.58m, true),
        [Jul(5)] = (59_961.58m, true)
    };

    /// <summary>The legs of T1 to T8 with an effect, each at its value in NZD (R10–R12).</summary>
    public static readonly IReadOnlyList<ReturnFlow> Flows =
    [
        Leg(Jun(15), 10, N1, "NZD", LegEffect.Flow, 60_000.00m, 60_000.00m, T1, TransactionType.TransferIn),
        Leg(Jun(16), 10, N1, "NZD", LegEffect.TradeFee, -30.00m, -30.00m, T2, TransactionType.Buy),
        Leg(Jun(18), 10, N1, "NZD", LegEffect.Internal, -17_000.00m, -17_000.00m, T3, TransactionType.FxConversion),
        Leg(Jun(18), 10, U1, "USD", LegEffect.Internal, 9_860.00m, 16_959.20m, T3, TransactionType.FxConversion),
        Leg(Jun(19), 10, U1, "USD", LegEffect.TradeFee, -10.00m, -17.25m, T4, TransactionType.Buy),
        Leg(Jun(22), 10, U1, "USD", LegEffect.Flow, 2_000.00m, 3_460.00m, T5, TransactionType.TransferIn),
        Leg(Jun(29), 10, N1, "NZD", LegEffect.Flow, -5_000.00m, -5_000.00m, T6, TransactionType.TransferOut),
        Leg(Jul(2), 3, N1, "NZD", LegEffect.AdvisoryFee, -17.75m, -17.75m, T7, TransactionType.Fee),
        Leg(Jul(2), 3, U1, "USD", LegEffect.AdvisoryFee, -4.24m, -7.36m, T8, TransactionType.Fee)
    ];

    public static ReturnFlow Leg(
        DateOnly day, int hour, Guid accountId, string currency, LegEffect effect, decimal? amount, decimal? value, Guid transactionId,
        TransactionType type) =>
        new(day, effect, value)
        {
            BookedAt = new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero),
            TransactionId = transactionId,
            Type = type,
            BasisType = type,
            AccountId = accountId,
            Currency = currency,
            AccountAmount = amount
        };

    public static IReadOnlyList<ReturnDay> Days(DateOnly from, DateOnly to)
    {
        var days = new List<ReturnDay>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var (value, complete) = Folded[day];
            days.Add(new ReturnDay(day, value, complete));
        }

        return days;
    }

    /// <summary>R8: the value of the day before <paramref name="from"/>; 0 and complete on the first day.</summary>
    public static (decimal Value, bool Complete) Opening(DateOnly from) =>
        Folded.TryGetValue(from.AddDays(-1), out var row) ? row : (0m, true);

    public static AccountReturn Compute(DateOnly from, DateOnly to, IReadOnlyList<ReturnFlow>? flows = null)
    {
        var (value, complete) = Opening(from);
        return AccountReturn.Compute(value, complete, Days(from, to), flows ?? Flows);
    }
}
