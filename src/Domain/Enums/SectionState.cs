namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-disclosure R25: whether a Customer has been given a section as it stands.</summary>
public enum SectionState
{
    /// <summary>No line in force names the section.</summary>
    NotGiven = 0,

    /// <summary>A line in force names it at a version that counts.</summary>
    Given = 1,

    /// <summary>Lines name it, and a later version changed it materially.</summary>
    Changed = 2
}
