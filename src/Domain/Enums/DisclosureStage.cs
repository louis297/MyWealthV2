namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-disclosure R7: when a section is due.</summary>
public enum DisclosureStage
{
    /// <summary>When the nature and scope of the advice is known.</summary>
    NatureAndScope = 0,

    /// <summary>When the advice is given.</summary>
    Advice = 1
}
