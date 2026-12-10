using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Reports.FundsUnderManagement;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;

/// <summary>
/// The worked example of funds-under-management-report §1.1 as the movement read gives it: Customer A of
/// customer-performance §1.1 with Adviser Ann, and Customer B with Adviser Ben and M1, read at 01:15 UTC on 8 July 2026
/// for 15 June to 5 July. M1 is 25,000.00 through 23 June, 23,000.00 to 28 June, 23,180.00 to 4 July and 23,410.00 on
/// 5 July.
/// </summary>
internal static class FundsReportFixture
{
    public static readonly DateTimeOffset GeneratedAt = new(2026, 7, 8, 1, 15, 0, TimeSpan.Zero);

    public static readonly Guid Ann = Guid.Parse("00000000-0000-0000-0000-0000000000e1");
    public static readonly Guid Ben = Guid.Parse("00000000-0000-0000-0000-0000000000e2");
    public static readonly Guid CustomerA = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    public static readonly Guid CustomerB = Guid.Parse("00000000-0000-0000-0000-0000000000c2");
    public static readonly Guid M1 = Guid.Parse("00000000-0000-0000-0000-0000000000d1");
    public static readonly Guid W1 = Guid.Parse("00000000-0000-0000-0000-000000000021");
    public static readonly Guid Aaa = Guid.Parse("00000000-0000-0000-0000-0000000000f1");

    public static FundsUnderManagementNames Names => new(
        "North Advisory",
        new Dictionary<Guid, string> { [Aaa] = "AAA" },
        new Dictionary<string, int> { ["NZD"] = 2, ["USD"] = 2 });

    public static FundsUnderManagementBinding Snapshot => new(Jun(15), Jul(5), """{"from":"2026-06-15","to":"2026-07-05"}""");

    private static decimal M1On(DateOnly day) =>
        day < Jun(24) ? 25_000.00m : day < Jun(29) ? 23_000.00m : day < Jul(5) ? 23_180.00m : 23_410.00m;

    /// <summary>The folded day of the firm: the day of Customer A with M1 in the NZD line; 14 June has M1 only.</summary>
    public static FoldedDay Folded(DateOnly day)
    {
        var m1 = M1On(day);
        if (day < Jun(15))
        {
            return new FoldedDay(day, new FoldedTotal("NZD", [new FoldLine("NZD", m1, FoldLineStatus.Folded, null, m1)], m1, true), m1, true, 1, 0, 0);
        }

        var a = PerformanceReportFixture.Folded(day);
        var lines = a.Fold.Lines
            .Select(line => line.Currency == "NZD" ? line with { Total = line.Total + m1, Value = line.Value + m1 } : line)
            .ToList();
        return new FoldedDay(day, new FoldedTotal("NZD", lines, a.Total + m1, a.Complete), a.Total + m1, a.Complete, a.Accounts + 1, 0, 0);
    }

    private static MovementFlow Payment(DateOnly day, Guid transactionId, TransactionType type, Guid customer, string customerName,
        Guid account, string accountName, Guid adviser, string currency, decimal amount, decimal value) =>
        new(day, new DateTimeOffset(day.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero), transactionId, type, customer, customerName, account,
            accountName, adviser, currency, amount, value, null, null);

    /// <summary>The movement of §1.1, as the route answers it (§8.1).</summary>
    public static FundsUnderManagementMovementRead Example
    {
        get
        {
            var days = new List<MovementDay>();
            var contributed = 25_000.00m;
            for (var day = Jun(15); day <= Jul(5); day = day.AddDays(1))
            {
                var (moneyIn, moneyOut) = day == Jun(15) ? (60_000.00m, 0.00m)
                    : day == Jun(22) ? (3_460.00m, 0.00m)
                    : day == Jun(24) ? (0.00m, 2_000.00m)
                    : day == Jun(29) ? (0.00m, 5_000.00m)
                    : (0.00m, 0.00m);
                contributed += moneyIn - moneyOut;
                days.Add(new MovementDay(Folded(day), moneyIn, moneyOut, day == Jul(2) ? 35.51m : 0.00m, contributed));
            }

            return new FundsUnderManagementMovementRead(
                "NZD",
                Jun(15),
                Jul(5),
                21,
                new MovementEnd(Folded(Jun(14)), 1),
                new MovementEnd(Folded(Jul(5)), 2),
                new MovementAmounts(63_460.00m, 7_000.00m, 56_460.00m, 0.00m, 35.51m, 47.25m, 82.76m, 0.00m, 0.00m, 1_911.58m, 1_947.09m),
                [
                    new MovementCurrency("NZD", 25_000.00m, 62_262.25m, 60_000.00m, 7_000.00m, -17_000.00m, 28.15m, 1_262.25m, 1_290.40m),
                    new MovementCurrency("USD", 0.00m, 12_145.76m, 2_000.00m, 0.00m, 9_860.00m, 4.24m, 285.76m, 290.00m)
                ],
                [
                    new MovementAdviser(Ann, "Ann Adviser", new MovementAdviserEnd(0.00m, true, 0, 0), new MovementAdviserEnd(59_961.58m, true, 1, 2),
                        new MovementAmounts(63_460.00m, 5_000.00m, 58_460.00m, 0.00m, 25.11m, 47.25m, 72.36m, 0.00m, 0.00m, 1_501.58m, 1_526.69m)),
                    new MovementAdviser(Ben, "Ben Adviser", new MovementAdviserEnd(25_000.00m, true, 1, 1), new MovementAdviserEnd(23_410.00m, true, 1, 1),
                        new MovementAmounts(0.00m, 2_000.00m, -2_000.00m, 0.00m, 10.40m, 0.00m, 10.40m, 0.00m, 0.00m, 410.00m, 420.40m))
                ],
                new MovementLargestFlows(
                    [
                        Payment(Jun(15), T1, TransactionType.TransferIn, CustomerA, "Ned North", N1, "Everyday", Ann, "NZD", 60_000.00m, 60_000.00m),
                        Payment(Jun(22), T5, TransactionType.TransferIn, CustomerA, "Ned North", U1, "US shares", Ann, "USD", 2_000.00m, 3_460.00m)
                    ],
                    [
                        Payment(Jun(29), T6, TransactionType.TransferOut, CustomerA, "Ned North", N1, "Everyday", Ann, "NZD", -5_000.00m, -5_000.00m),
                        Payment(Jun(24), W1, TransactionType.TransferOut, CustomerB, "Bea Customer", M1, "Savings", Ben, "NZD", -2_000.00m, -2_000.00m)
                    ],
                    0),
                days);
        }
    }

    public static FundsUnderManagementContent Build(FundsUnderManagementMovementRead? movement = null) =>
        FundsUnderManagementReport.Build(movement ?? Example, Names, Snapshot, GeneratedAt, GeneratedAt);

    /// <summary>A day of the read that is not complete: its total without a part, as the series gives it.</summary>
    public static MovementEnd Incomplete(MovementEnd end, int incompleteAccounts = 1) =>
        end with { Day = end.Day with { Complete = false, IncompleteAccounts = incompleteAccounts } };
}
