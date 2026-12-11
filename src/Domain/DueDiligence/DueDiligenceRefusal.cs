namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Why a value of a due diligence record cannot be stored: the field it belongs to and a message that names the field
/// and the rule, never the value that was sent (due-diligence-records R28).
/// </summary>
public sealed record DueDiligenceRefusal(string Field, string Message);
