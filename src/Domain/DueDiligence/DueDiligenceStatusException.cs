namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-decision R6, R11 to R13, R17: an action the status of a record does not allow. Its message is the one a
/// refusal at <c>errors.Status</c> gives.
/// </summary>
public sealed class DueDiligenceStatusException(string message) : DomainException(message);
