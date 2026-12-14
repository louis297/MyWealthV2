namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-screening R6: the screening settings of a Tenant. <see cref="Connection"/> is the name of a screening
/// connection, or null when the firm uses no provider; <see cref="ApprovalWaits"/> says whether an approval waits for
/// an answer (R34); <see cref="RepeatDays"/> is how often an approved record is screened again, or null (R13).
/// </summary>
public sealed record ScreeningSettings(string? Connection, bool ApprovalWaits, int? RepeatDays)
{
    public const string ShapeMessage =
        "Screening must give a connection or null, approvalWaits as true or false, and repeatDays as null or a number from 1 to 366.";

    /// <summary>R6: no connection, "approval waits" and 30 days.</summary>
    public static ScreeningSettings Starting { get; } = new(null, true, 30);

    public static ScreeningSettings Create(string? connection, bool approvalWaits, int? repeatDays) =>
        new(connection, approvalWaits, repeatDays);
}
