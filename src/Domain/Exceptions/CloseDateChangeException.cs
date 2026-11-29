namespace MyWealthV2.Domain.Exceptions;

/// <summary>Period-close R8: a change of the close date that is refused, with the request field it is about.</summary>
public class CloseDateChangeException(string field, string message) : DomainException(message)
{
    public const string ClosedThroughField = "ClosedThrough";

    public const string NoteField = "Note";

    /// <summary><see cref="ClosedThroughField"/> or <see cref="NoteField"/>.</summary>
    public string Field { get; } = field;
}
