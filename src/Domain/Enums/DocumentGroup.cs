namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-enhanced R20: the group of a document, worked out from its type.</summary>
public enum DocumentGroup
{
    /// <summary>The eleven types of KY2.</summary>
    Identity = 0,

    /// <summary>The seven types of KY5: evidence of a source or of an address.</summary>
    Supporting = 1
}
