using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The firm assigns a portfolio only on advice, and the assignment names none that will do (api-design §4.2
/// <c>advice_required</c>; advice-assignments R13, R14). The detail names no Customer, no record and no person.</summary>
public sealed class AdviceRequiredException(AdviceGateFailure failure, int adviceMonths)
    : ProblemException(
        ProblemKind.Rule,
        "advice_required",
        "Advice is required",
        $"This firm assigns a portfolio only on advice. {Part(failure, adviceMonths)}")
{
    private static string Part(AdviceGateFailure failure, int adviceMonths) => failure switch
    {
        AdviceGateFailure.NoRecommendation => "Name a recommendation of an advice record of the customer.",
        AdviceGateFailure.AnotherPortfolio => "The recommendation named is for another portfolio.",
        AdviceGateFailure.TooOld => $"The advice named was given more than {adviceMonths} months ago.",
        AdviceGateFailure.NotAccepted => "The customer has not accepted the advice named.",
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null)
    };
}
