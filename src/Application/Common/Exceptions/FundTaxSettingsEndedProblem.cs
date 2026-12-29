namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The last day on which the managed fund is a multi-rate PIE has passed, so what its tax settings state can no longer be written
/// (api-design §4.2 <c>fund_tax_settings_ended</c>; fund-limits R24).
/// </summary>
public sealed class FundTaxSettingsEndedProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "fund_tax_settings_ended",
        "Fund tax settings have ended",
        "The last day on which the fund is a multi-rate PIE has passed, so its tax settings cannot be stated, changed or deleted.");
