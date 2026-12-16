using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.AccountMonitoring;

/// <summary>Account-monitoring R30, R32: one whole number for each band of risk rating.</summary>
public sealed record BandNumbers(int Low, int Medium, int High)
{
    /// <summary>R32: the number of <paramref name="band"/>.</summary>
    public int For(RiskBand band) => band switch
    {
        RiskBand.Low => Low,
        RiskBand.Medium => Medium,
        _ => High
    };

    internal bool Within(int min, int max) => new[] { Low, Medium, High }.All(number => number >= min && number <= max);
}

/// <summary>
/// Account-monitoring R30 to R32: the monitoring settings of a Tenant. Which of the five rules the check works out, and
/// their numbers: a percent of the expected deposits per band, the days of the window of <c>InAndOut</c> per band, its one
/// percent, and the days of <c>NewPayee</c> per band. Starting values, not rules of law (R31).
/// </summary>
public sealed record MonitoringSettings
{
    public const int PercentMin = 100;
    public const int PercentMax = 1000;
    public const int DaysMin = 1;
    public const int DaysMax = 90;
    public const int InAndOutPercentMin = 1;
    public const int InAndOutPercentMax = 100;

    public const string ShapeMessage =
        "Monitoring must give rules as a list of PayerName, ExpectedDeposits, InAndOut, NewPayee and OwnerChange without a repeat, and its numbers within their limits.";

    /// <summary>The rules the check can work out, in their order; <see cref="MonitoringRule.RaisedByPerson"/> is not one.</summary>
    public static IReadOnlyList<MonitoringRule> CheckRules { get; } =
    [
        MonitoringRule.PayerName, MonitoringRule.ExpectedDeposits, MonitoringRule.InAndOut, MonitoringRule.NewPayee,
        MonitoringRule.OwnerChange
    ];

    /// <summary>R30: all five rules; 200, 150 and 100 percent; 7, 14 and 30 days; 50 percent; 7, 14 and 30 days.</summary>
    public static MonitoringSettings Starting { get; } = new(
        CheckRules, new BandNumbers(200, 150, 100), new BandNumbers(7, 14, 30), 50, new BandNumbers(7, 14, 30));

    private MonitoringSettings(
        IReadOnlyList<MonitoringRule> rules,
        BandNumbers expectedDepositsPercent,
        BandNumbers inAndOutDays,
        int inAndOutPercent,
        BandNumbers newPayeeDays)
    {
        Rules = rules;
        ExpectedDepositsPercent = expectedDepositsPercent;
        InAndOutDays = inAndOutDays;
        InAndOutPercent = inAndOutPercent;
        NewPayeeDays = newPayeeDays;
    }

    /// <summary>The rules the check works out, in the order of <see cref="CheckRules"/>.</summary>
    public IReadOnlyList<MonitoringRule> Rules { get; }

    public BandNumbers ExpectedDepositsPercent { get; }

    public BandNumbers InAndOutDays { get; }

    public int InAndOutPercent { get; }

    public BandNumbers NewPayeeDays { get; }

    /// <summary>Whether the check works out <paramref name="rule"/>.</summary>
    public bool Runs(MonitoringRule rule) => Rules.Contains(rule);

    /// <summary>R30: rules of the five without a repeat, and every number within its limits.</summary>
    public static MonitoringSettings Create(
        IReadOnlyCollection<MonitoringRule> rules,
        BandNumbers expectedDepositsPercent,
        BandNumbers inAndOutDays,
        int inAndOutPercent,
        BandNumbers newPayeeDays)
    {
        if (rules is null
            || rules.Any(rule => !CheckRules.Contains(rule))
            || rules.Distinct().Count() != rules.Count
            || expectedDepositsPercent is null || !expectedDepositsPercent.Within(PercentMin, PercentMax)
            || inAndOutDays is null || !inAndOutDays.Within(DaysMin, DaysMax)
            || inAndOutPercent < InAndOutPercentMin || inAndOutPercent > InAndOutPercentMax
            || newPayeeDays is null || !newPayeeDays.Within(DaysMin, DaysMax))
        {
            throw new DomainException(ShapeMessage);
        }

        return new MonitoringSettings(
            CheckRules.Where(rules.Contains).ToList(), expectedDepositsPercent, inAndOutDays, inAndOutPercent, newPayeeDays);
    }

    public bool Equals(MonitoringSettings? other) =>
        other is not null
        && Rules.SequenceEqual(other.Rules)
        && ExpectedDepositsPercent == other.ExpectedDepositsPercent
        && InAndOutDays == other.InAndOutDays
        && InAndOutPercent == other.InAndOutPercent
        && NewPayeeDays == other.NewPayeeDays;

    public override int GetHashCode() =>
        HashCode.Combine(Rules.Count, ExpectedDepositsPercent, InAndOutDays, InAndOutPercent, NewPayeeDays);
}
