namespace MyWealthV2.Domain.AccountMonitoring;

/// <summary>Account-monitoring R25, R26: why a suspicion record cannot be opened or decided as asked: the field and a
/// message that names the field and the rule, never the value that was sent (R40).</summary>
public sealed class SuspicionRecordRefusal(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}
