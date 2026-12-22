namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>
/// Why something of an advice record cannot be stored or done: the key it is reported at and a message that names the field and
/// the rule, never the value that was sent (advice-records R46).
/// </summary>
public sealed record AdviceRefusal(string Field, string Message);
