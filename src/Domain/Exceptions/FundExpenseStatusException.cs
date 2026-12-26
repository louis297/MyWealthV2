namespace MyWealthV2.Domain.Exceptions;

/// <summary>The fund expense is not in a status its move starts from, or the person may not make the move (fund-charges R8 to
/// R10).</summary>
public class FundExpenseStatusException(string message) : DomainException(message);
