namespace MyWealthV2.Domain.Exceptions;

/// <summary>The fund charge payment is not in a status its move starts from (fund-charges R26 to R29).</summary>
public class FundChargePaymentStatusException(string message) : DomainException(message);
