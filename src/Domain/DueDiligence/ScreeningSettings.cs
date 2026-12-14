using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-screening R6: the screening settings of a Tenant. <see cref="Connection"/> is the name of a screening
/// connection, or null when the firm uses no provider; <see cref="ApprovalWaits"/> says whether an approval waits for
/// an answer (R34); <see cref="RepeatDays"/> is how often an approved record is screened again, or null (R13).
/// </summary>
public sealed record ScreeningSettings(string? Connection, bool ApprovalWaits, int? RepeatDays)
{
    public const int RepeatDaysMax = 366;

    public const string ShapeMessage =
        "Screening must give a connection or null, approvalWaits as true or false, and repeatDays as null or a number from 1 to 366.";

    /// <summary>R6: no connection, "approval waits" and 30 days. Starting values, not rules of law.</summary>
    public static ScreeningSettings Starting { get; } = new(null, true, 30);

    /// <summary>R6: a connection that is a connection name or none, and a repeat of 1 to 366 days or none.</summary>
    public static ScreeningSettings Create(string? connection, bool approvalWaits, int? repeatDays)
    {
        if ((connection is not null && !BankConnectionName.IsValid(connection)) || repeatDays is < 1 or > RepeatDaysMax)
        {
            throw new DomainException(ShapeMessage);
        }

        return new ScreeningSettings(connection, approvalWaits, repeatDays);
    }
}
