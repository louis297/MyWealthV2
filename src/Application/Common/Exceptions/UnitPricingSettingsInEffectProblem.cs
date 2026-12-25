namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>
/// The row of pricing settings of a managed fund has reached its first day, so it cannot be changed or deleted
/// (api-design §4.2 <c>unit_pricing_settings_in_effect</c>; fund-units R11).
/// </summary>
public sealed class UnitPricingSettingsInEffectProblem()
    : ProblemException(
        ProblemKind.Conflict,
        "unit_pricing_settings_in_effect",
        "Pricing settings are in effect",
        "The pricing settings row has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead.");
