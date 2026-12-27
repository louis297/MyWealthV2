namespace MyWealthV2.Domain.Exceptions;

/// <summary>A pricing error, or a compensation line of one, does not take this step in the state it is in
/// (fund-pricing-errors R12, R21, R22, R29).</summary>
public class PricingErrorStatusException(string message) : DomainException(message);
