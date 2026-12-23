namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-disclosure R26: whether a Customer has been given the statement of their Adviser as it stands.</summary>
public enum AdviserStatementState
{
    /// <summary>The firm has written none for the Adviser.</summary>
    NoStatement = 0,
    NotGiven = 1,
    Given = 2,
    Changed = 3
}
