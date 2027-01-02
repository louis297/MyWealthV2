namespace MyWealthV2.Domain.Exceptions;

/// <summary>A value of a fund tax payment that a person gave and that is refused (docs/features/fund-tax.md R29, R46). <see cref="Field"/> is
/// the field of the request.</summary>
public class FundTaxPaymentFieldException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}
