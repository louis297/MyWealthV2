namespace MyWealthV2.Domain.Exceptions;

/// <summary>The dealing instruction is not in a state its change starts from (fund-dealing R11, R12).</summary>
public class DealingInstructionStatusException(string message) : DomainException(message);
