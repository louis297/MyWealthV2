namespace MyWealthV2.Domain.Exceptions;

/// <summary>The start day of a managed fund is in the past, or may not change any more (managed-funds R4, R6).</summary>
public class ManagedFundStartDateException(string message) : DomainException(message);
