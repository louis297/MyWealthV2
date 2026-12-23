namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R30: the disclosure setting of a Tenant: whether an advice record is given only after the
/// disclosure of the first stage.</summary>
public sealed record DisclosureSettings(bool AdviceNeedsDisclosure)
{
    public const string ShapeMessage = "Disclosure must give adviceNeedsDisclosure as true or false.";

    /// <summary>R30: off. A starting value, not a rule of law.</summary>
    public static DisclosureSettings Starting { get; } = new(false);
}
