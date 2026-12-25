namespace MyWealthV2.Domain.Exceptions;

/// <summary>The unit price does not take this decision as it stands (fund-units R28–R31).</summary>
public class UnitPriceStatusException(string message) : DomainException(message);
