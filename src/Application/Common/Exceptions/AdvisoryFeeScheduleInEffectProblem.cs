namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The advisory fee schedule row has reached its first day, so it cannot be updated or deleted
/// (api-design §4.2 <c>advisory_fee_schedule_in_effect</c>; advisory-fee-accrual R6).
/// </summary>
public sealed class AdvisoryFeeScheduleInEffectProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "advisory_fee_schedule_in_effect",
        "Advisory fee schedule is in effect",
        "This schedule has reached its first day, so it can't be changed. Add a new schedule from a later date instead.");
