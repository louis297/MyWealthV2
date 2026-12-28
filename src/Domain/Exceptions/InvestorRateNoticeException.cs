namespace MyWealthV2.Domain.Exceptions;

/// <summary>An investor rate notice that cannot be recorded (docs/features/fund-tax.md R5). <paramref name="field"/> is the name of
/// the property that is wrong.</summary>
public class InvestorRateNoticeException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}
