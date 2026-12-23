using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R32: the parts of the gate, in the order they are looked at.</summary>
public enum DisclosureGatePart
{
    /// <summary>The stage is complete now, and was not on the day of the advice.</summary>
    GivenLater,

    /// <summary>No section of the stage had a text.</summary>
    NoStatement,

    /// <summary>A section of the stage was not given, or changed since.</summary>
    Sections,

    NoAdviserStatement,

    /// <summary>The statement of the Adviser was not given, or changed since.</summary>
    AdviserStatement
}

/// <summary>R32: the part a give fails. <paramref name="Sections"/> are those not given or changed since, for the part
/// <see cref="DisclosureGatePart.Sections"/>; empty for any other.</summary>
public sealed record DisclosureGateFailure(DisclosureGatePart Part, IReadOnlyList<DisclosureSection> Sections);

/// <summary>Advice-disclosure R32, R33: whether an advice record may be given under the disclosure setting of the Tenant. It asks
/// for the first stage only.</summary>
public static class DisclosureGate
{
    /// <summary>Null when the give is taken, else the part that fails.</summary>
    public static DisclosureGateFailure? Check(DisclosureSettings settings, DisclosureState onTheDay, DisclosureState now)
    {
        if (!settings.AdviceNeedsDisclosure || onTheDay.NatureAndScope == StageState.Complete)
        {
            return null;
        }

        if (now.NatureAndScope == StageState.Complete)
        {
            return Failure(DisclosureGatePart.GivenLater);
        }

        var sections = onTheDay.Of(DisclosureStage.NatureAndScope);
        if (sections.Count == 0)
        {
            return Failure(DisclosureGatePart.NoStatement);
        }

        var open = sections.Where(entry => entry.State != SectionState.Given).Select(entry => entry.Section).ToArray();
        if (open.Length > 0)
        {
            return Failure(DisclosureGatePart.Sections, open);
        }

        return Failure(onTheDay.Adviser.State == AdviserStatementState.NoStatement
            ? DisclosureGatePart.NoAdviserStatement
            : DisclosureGatePart.AdviserStatement);

        static DisclosureGateFailure Failure(DisclosureGatePart part, params DisclosureSection[] sections) => new(part, sections);
    }
}
