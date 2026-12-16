using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>Account-monitoring R30: the stored monitoring settings of a <see cref="Tenant"/>, one row of a table of its
/// own, so that neither the settings nor a run of the check change the row version of the Tenant.</summary>
public class TenantMonitoringSettings
{
    private TenantMonitoringSettings()
    {
    }

    public bool RulePayerName { get; private set; }
    public bool RuleExpectedDeposits { get; private set; }
    public bool RuleInAndOut { get; private set; }
    public bool RuleNewPayee { get; private set; }
    public bool RuleOwnerChange { get; private set; }
    public int ExpectedDepositsPercentLow { get; private set; }
    public int ExpectedDepositsPercentMedium { get; private set; }
    public int ExpectedDepositsPercentHigh { get; private set; }
    public int InAndOutDaysLow { get; private set; }
    public int InAndOutDaysMedium { get; private set; }
    public int InAndOutDaysHigh { get; private set; }
    public int InAndOutPercent { get; private set; }
    public int NewPayeeDaysLow { get; private set; }
    public int NewPayeeDaysMedium { get; private set; }
    public int NewPayeeDaysHigh { get; private set; }

    /// <summary>The settings the row holds.</summary>
    public MonitoringSettings Settings => MonitoringSettings.Create(
        MonitoringSettings.CheckRules.Where(Holds).ToList(),
        new BandNumbers(ExpectedDepositsPercentLow, ExpectedDepositsPercentMedium, ExpectedDepositsPercentHigh),
        new BandNumbers(InAndOutDaysLow, InAndOutDaysMedium, InAndOutDaysHigh),
        InAndOutPercent,
        new BandNumbers(NewPayeeDaysLow, NewPayeeDaysMedium, NewPayeeDaysHigh));

    internal static TenantMonitoringSettings From(MonitoringSettings settings)
    {
        var row = new TenantMonitoringSettings();
        row.Apply(settings);
        return row;
    }

    internal void Apply(MonitoringSettings settings)
    {
        RulePayerName = settings.Runs(MonitoringRule.PayerName);
        RuleExpectedDeposits = settings.Runs(MonitoringRule.ExpectedDeposits);
        RuleInAndOut = settings.Runs(MonitoringRule.InAndOut);
        RuleNewPayee = settings.Runs(MonitoringRule.NewPayee);
        RuleOwnerChange = settings.Runs(MonitoringRule.OwnerChange);
        (ExpectedDepositsPercentLow, ExpectedDepositsPercentMedium, ExpectedDepositsPercentHigh) =
            (settings.ExpectedDepositsPercent.Low, settings.ExpectedDepositsPercent.Medium, settings.ExpectedDepositsPercent.High);
        (InAndOutDaysLow, InAndOutDaysMedium, InAndOutDaysHigh) =
            (settings.InAndOutDays.Low, settings.InAndOutDays.Medium, settings.InAndOutDays.High);
        InAndOutPercent = settings.InAndOutPercent;
        (NewPayeeDaysLow, NewPayeeDaysMedium, NewPayeeDaysHigh) =
            (settings.NewPayeeDays.Low, settings.NewPayeeDays.Medium, settings.NewPayeeDays.High);
    }

    private bool Holds(MonitoringRule rule) => rule switch
    {
        MonitoringRule.PayerName => RulePayerName,
        MonitoringRule.ExpectedDeposits => RuleExpectedDeposits,
        MonitoringRule.InAndOut => RuleInAndOut,
        MonitoringRule.NewPayee => RuleNewPayee,
        MonitoringRule.OwnerChange => RuleOwnerChange,
        _ => false
    };
}
