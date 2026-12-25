namespace MyWealthV2.Domain.Exceptions;

/// <summary>The managed fund is not in a state its action starts from (managed-funds R6, R7).</summary>
public class ManagedFundStatusException(string message) : DomainException(message);
