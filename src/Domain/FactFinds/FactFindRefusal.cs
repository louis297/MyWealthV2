namespace MyWealthV2.Domain.FactFinds;

/// <summary>
/// Why a part of a fact find cannot be stored: the key it is reported at and a message that names the field and the rule,
/// never the value that was sent (fact-finds R30).
/// </summary>
public sealed record FactFindRefusal(string Field, string Message);
