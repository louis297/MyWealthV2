namespace MyWealthV2.Domain.AccountMonitoring;

/// <summary>
/// Account-monitoring R10 to R13: the arithmetic of each monitoring rule, and nothing else. Each function depends on what
/// it is given: no clock, no store.
/// </summary>
public static class MonitoringRules
{
    /// <summary>R13: the UTC day of the request minus the UTC day the nominated bank account was verified is less than
    /// <paramref name="days"/>.</summary>
    public static bool NewPayee(DateOnly requestedOn, DateOnly verifiedOn, int days) =>
        requestedOn.DayNumber - verifiedOn.DayNumber < days;
}
