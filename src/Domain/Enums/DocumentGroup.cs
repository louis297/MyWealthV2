namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-enhanced R20: the group of a document, worked out from its type.</summary>
public enum DocumentGroup
{
    /// <summary>The eleven types of KY2.</summary>
    Identity = 0,

    /// <summary>The seven types of KY5: evidence of a source or of an address.</summary>
    Supporting = 1,

    /// <summary>Due-diligence-entities R28: the five types that show what an entity is, who is behind it, or an
    /// authority to act.</summary>
    Entity = 2
}
