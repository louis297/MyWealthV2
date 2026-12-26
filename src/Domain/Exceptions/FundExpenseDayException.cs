namespace MyWealthV2.Domain.Exceptions;

/// <summary>A day of a fund expense is not one the move allows: the first day at its approval, or the last day of a stop
/// (fund-charges R9, R10).</summary>
public class FundExpenseDayException(string message) : DomainException(message);
