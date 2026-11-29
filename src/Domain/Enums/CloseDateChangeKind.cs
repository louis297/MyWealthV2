namespace MyWealthV2.Domain.Enums;

/// <summary>Period-close R8: a change of the close date moves it forward (a close) or back (a reopening).</summary>
public enum CloseDateChangeKind
{
    Close = 0,
    Reopen = 1
}
