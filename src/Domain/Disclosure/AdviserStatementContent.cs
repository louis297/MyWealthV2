namespace MyWealthV2.Domain.Disclosure;

/// <summary>
/// Advice-disclosure R13, R14: what one write of an adviser statement carries, as it was sent. A member that was not sent is
/// <c>null</c>; <see cref="Refusals"/> says what cannot be stored.
/// </summary>
public sealed record AdviserStatementContent(bool? FinancialAdviser, string? Reliability, bool? Material)
{
    public const int ReliabilityMaxLength = 2000;

    public const string FinancialAdviserMessage = "FinancialAdviser is required, true or false.";

    public const string ReliabilityMessage = "Reliability must be at most 2000 characters.";

    public const string MaterialMessage = "Material is required, true or false.";

    /// <summary>R14: what of the shape cannot be stored; empty when it can.</summary>
    public IReadOnlyList<DisclosureRefusal> Refusals()
    {
        var refusals = new List<DisclosureRefusal>();
        if (FinancialAdviser is null)
        {
            refusals.Add(new DisclosureRefusal(nameof(FinancialAdviser), FinancialAdviserMessage));
        }

        if (DisclosureStatementContent.Normalise(Reliability)?.Length > ReliabilityMaxLength)
        {
            refusals.Add(new DisclosureRefusal(nameof(Reliability), ReliabilityMessage));
        }

        if (Material is null)
        {
            refusals.Add(new DisclosureRefusal(nameof(Material), MaterialMessage));
        }

        return refusals;
    }
}
