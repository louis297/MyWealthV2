namespace MyWealthV2.Domain.Reports;

/// <summary>
/// Report-batches R31: whether a report is on for a Customer as an automatic report. A stored choice wins; with none the
/// default holds, and the default is off.
/// </summary>
public static class AutomaticReports
{
    public const bool DefaultEnabled = true;

    public static bool IsOn(bool? choice) => throw new NotImplementedException();
}
