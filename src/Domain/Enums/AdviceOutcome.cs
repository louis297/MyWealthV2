namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R32: what the Customer decided about the advice, as a person of the firm heard it.</summary>
public enum AdviceOutcome
{
    Accepted = 0,
    Declined = 1,

    /// <summary>The note of the decision says which part.</summary>
    AcceptedInPart = 2
}
