namespace MyWealthV2.Domain.Exceptions;

/// <summary>The dividend is not in a state its move starts from, or the person may not make the move (dividends R67 to
/// R69).</summary>
public class CorporateActionStatusException(string message) : DomainException(message);
