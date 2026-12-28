namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The target investment mix of a managed fund has reached its first day, so it cannot be changed or deleted
/// (api-design §4.2 <c>target_investment_mix_in_effect</c>; fund-update R8).
/// </summary>
public sealed class TargetInvestmentMixInEffectProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "target_investment_mix_in_effect",
        "Target investment mix is in effect",
        "The target investment mix has reached its first day, so it cannot be changed or deleted. Add a new one from a later date instead.");
