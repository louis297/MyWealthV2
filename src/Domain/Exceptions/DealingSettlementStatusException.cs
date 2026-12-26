namespace MyWealthV2.Domain.Exceptions;

/// <summary>The dealing settlement is not in a status its move starts from (fund-dealing R25 to R29).</summary>
public class DealingSettlementStatusException(string message) : DomainException(message);
