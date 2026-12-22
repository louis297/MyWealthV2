namespace MyWealthV2.Domain.RiskProfiles;

/// <summary>
/// Why a questionnaire or an assessment cannot be stored: the key it is reported at and a message that names the field and the
/// rule, never the value that was sent (risk-profiles R35).
/// </summary>
public sealed record RiskProfileRefusal(string Field, string Message);
