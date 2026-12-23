namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-review R5: where an advice review reason is. It goes from <see cref="Open"/> to <see cref="Closed"/> and
/// never back.</summary>
public enum AdviceReviewReasonStatus
{
    Open = 0,
    Closed = 1
}
