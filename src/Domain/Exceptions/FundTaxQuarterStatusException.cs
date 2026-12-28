namespace MyWealthV2.Domain.Exceptions;

/// <summary>A step that a fund tax quarter does not take in the status it has (docs/features/fund-tax.md R18, R29).</summary>
public class FundTaxQuarterStatusException(string message) : DomainException(message);
