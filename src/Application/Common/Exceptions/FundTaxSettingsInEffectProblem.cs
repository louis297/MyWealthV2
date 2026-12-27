namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The day from which the managed fund is a multi-rate PIE has come, so its tax settings cannot be changed or deleted
/// (api-design §4.2 <c>fund_tax_settings_in_effect</c>; fund-income R5).
/// </summary>
public sealed class FundTaxSettingsInEffectProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "fund_tax_settings_in_effect",
        "Fund tax settings are in effect",
        "The fund is a multi-rate PIE from a day that has come, so its tax settings cannot be changed or deleted.");
