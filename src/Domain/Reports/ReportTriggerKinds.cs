namespace MyWealthV2.Domain.Reports;

/// <summary>Reports §5, trade-confirmation R8: how an execution came to be.</summary>
public static class ReportTriggerKinds
{
    public const string Manual = "Manual";

    public const string Scheduled = "Scheduled";

    public const string Event = "Event";
}
