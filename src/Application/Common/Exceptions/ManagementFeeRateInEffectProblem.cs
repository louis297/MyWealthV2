namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The management fee rate of a managed fund has reached its first day, so it cannot be changed or deleted
/// (api-design §4.2 <c>management_fee_rate_in_effect</c>; fund-charges R5).
/// </summary>
public sealed class ManagementFeeRateInEffectProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "management_fee_rate_in_effect",
        "Management fee rate is in effect",
        "The management fee rate has reached its first day, so it cannot be changed or deleted. Add a new rate from a later date instead.");
