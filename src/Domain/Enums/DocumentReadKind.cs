namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R33, R34: what a recorded read of an identity document returned.</summary>
public enum DocumentReadKind
{
    /// <summary>The full number of the document (R32).</summary>
    Number = 0,

    /// <summary>The bytes of a copy (R20).</summary>
    Copy = 1
}
