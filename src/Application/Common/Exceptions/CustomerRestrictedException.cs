namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The Customer is restricted, so this action is refused (api-design §4.2 <c>customer_restricted</c>;
/// due-diligence-decision R33, R37). The detail names the action and never the reason of the restriction.</summary>
public sealed class CustomerRestrictedException(string action)
    : ProblemException(
        ProblemKind.Rule,
        "customer_restricted",
        "Customer is restricted",
        $"Cannot {action} while the customer is restricted. A firm administrator can lift the restriction.");
