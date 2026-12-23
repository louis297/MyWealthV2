using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R6, R7: the seven sections in their order, and the stage of each.</summary>
public static class DisclosureSections
{
    public static IReadOnlyList<DisclosureSection> All { get; } = Enum.GetValues<DisclosureSection>().Order().ToList();

    /// <summary>R7: the complaints and the duties are given with the advice; the rest when its nature and scope is known.</summary>
    public static DisclosureStage StageOf(DisclosureSection section) =>
        section is DisclosureSection.Complaints or DisclosureSection.Duties ? DisclosureStage.Advice : DisclosureStage.NatureAndScope;
}
