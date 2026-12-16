namespace MyWealthV2.Domain.Enums;

/// <summary>Account-monitoring R4: the kind of fact an alert is about.</summary>
public enum AlertSubjectKind
{
    Transaction = 0,
    Withdrawal = 1,
    InKindTransfer = 2
}
