namespace MyWealthV2.Domain.Enums;

/// <summary>Account-monitoring R25, R26: a suspicion record waits for a decision, or the firm reported it or did not.</summary>
public enum SuspicionStatus
{
    Open = 0,
    Reported = 1,
    NotReported = 2
}
