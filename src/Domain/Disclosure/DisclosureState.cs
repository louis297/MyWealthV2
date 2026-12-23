using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R24 to R27: what a Customer has been given of the disclosure of their firm and of their Adviser.
/// <paramref name="Statement"/> is the version looked at, or null for version 0; <paramref name="Sections"/> has an entry for
/// each section with a text in it, in the order of R6.</summary>
public sealed record DisclosureState(
    DisclosureStatementVersion? Statement,
    IReadOnlyList<SectionDisclosure> Sections,
    AdviserDisclosure Adviser,
    StageState NatureAndScope,
    StageState Advice)
{
    /// <summary>The entries of one stage.</summary>
    public IReadOnlyList<SectionDisclosure> Of(DisclosureStage stage) => Sections.Where(entry => entry.Stage == stage).ToList();
}

/// <summary>R25, R36: one section. <paramref name="Given"/> is the line in force with the highest version that names it, and
/// <paramref name="Changes"/> the versions after that one that changed the section materially.</summary>
public sealed record SectionDisclosure(
    DisclosureSection Section,
    int ChangedIn,
    SectionState State,
    DisclosureLine? Given,
    IReadOnlyList<DisclosureStatementVersion> Changes)
{
    public DisclosureStage Stage => DisclosureSections.StageOf(Section);
}

/// <summary>R26: the statement of the Customer's Adviser. <paramref name="Statement"/> is the version looked at, or null for
/// version 0.</summary>
public sealed record AdviserDisclosure(AdviserStatementVersion? Statement, AdviserStatementState State, DisclosureLine? Given);
