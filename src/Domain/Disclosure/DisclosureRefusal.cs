namespace MyWealthV2.Domain.Disclosure;

/// <summary>
/// Why something of a disclosure cannot be stored or done: the key it is reported at and a message that names the field and the
/// rule, never the value that was sent (advice-disclosure R40).
/// </summary>
public sealed record DisclosureRefusal(string Field, string Message);
