using MyWealthV2.Domain.Disclosure;

namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The firm gives advice only after its disclosure, and the first stage was not complete on the day of the advice
/// (api-design §4.2 <c>disclosure_required</c>; advice-disclosure R32). The detail names sections, and no Customer, no person
/// and no text.</summary>
public sealed class DisclosureRequiredException(DisclosureGateFailure failure)
    : ProblemException(
        ProblemKind.Rule,
        "disclosure_required",
        "Disclosure is required",
        $"This firm gives advice only after its disclosure. {Part(failure)}")
{
    private static string Part(DisclosureGateFailure failure) => failure.Part switch
    {
        DisclosureGatePart.GivenLater => "The disclosure was given after the day of the advice.",
        DisclosureGatePart.NoStatement => "The firm had no disclosure statement on the day of the advice.",
        DisclosureGatePart.Sections =>
            $"The customer has not been given these sections, or they have changed since: {string.Join(", ", failure.Sections)}.",
        DisclosureGatePart.NoAdviserStatement => "The adviser who gave the advice has no adviser statement.",
        DisclosureGatePart.AdviserStatement =>
            "The customer has not been given the statement of the adviser who gave the advice, or it has changed since.",
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure.Part, null)
    };
}
