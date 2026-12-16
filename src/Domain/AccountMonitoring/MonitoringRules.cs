using MyWealthV2.Domain.DueDiligence;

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

    /// <summary>R10: the payer name of a deposit does not hold one of the Customer's <paramref name="names"/>, by the
    /// comparison of due-diligence-review R12. A payer name that is missing, or has no letter and no digit, differs: the
    /// firm cannot tell who paid.</summary>
    public static bool PayerDiffers(string? payerName, IEnumerable<string?> names) =>
        !AccountNameComparison.HoldsAny(payerName, names);

    /// <summary>R10: two payers are the same when their names reduce to the same text and their masked accounts are
    /// equal.</summary>
    public static bool SamePayer(string? nameA, string? accountA, string? nameB, string? accountB) =>
        AccountNameComparison.Reduce(nameA) == AccountNameComparison.Reduce(nameB)
        && string.Equals(accountA, accountB, StringComparison.Ordinal);

    /// <summary>R11: the deposits received are more than the expected amount times <paramref name="percent"/>, divided by
    /// 100. An expectation of 0 is an expectation: the first deposit passes it.</summary>
    public static bool DepositsExceed(decimal received, decimal expected, int percent) =>
        received > expected * percent / 100m;

    /// <summary>R12: something came in, and the smaller of what came in and what is asked out is at least
    /// <paramref name="percent"/> percent of the larger.</summary>
    public static bool InAndOut(decimal paidIn, decimal paidOut, int percent) =>
        paidIn > 0m && Math.Min(paidIn, paidOut) * 100m >= percent * Math.Max(paidIn, paidOut);
}
