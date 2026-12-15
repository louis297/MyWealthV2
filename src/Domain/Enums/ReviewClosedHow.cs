namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-review R24, R25: how a review reason was closed.</summary>
public enum ReviewClosedHow
{
    /// <summary>R24: by the approval of a submission that answers it.</summary>
    Approval = 0,

    /// <summary>R25: by a no-update decision that names it.</summary>
    NoUpdate = 1
}
