using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Portfolios.Commands.LinkAssignmentAdvice;

/// <summary>Advice-assignments R9: <c>POST /accounts/{id}/portfolio/advice</c>.</summary>
[Authorize(Policy = Policies.TransactionsCreate)]
public class LinkAssignmentAdviceCommand : IRequest;

public class LinkAssignmentAdviceCommandHandler : IRequestHandler<LinkAssignmentAdviceCommand>
{
    public Task Handle(LinkAssignmentAdviceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
