namespace MyWealthV2.Domain.Reports;

/// <summary>
/// The kind of the failure of a Failed report execution (docs/features/report-batches.md R15). <see cref="Refused"/>: the
/// generator ended with a refusal, so the message is one the platform wrote for a caller. <see cref="Faulted"/>: anything
/// else.
/// </summary>
public static class ReportFailureKinds
{
    public const string Refused = "Refused";

    public const string Faulted = "Faulted";
}
