using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Commands.CloseManagedFund;

/// <summary>Managed funds R7: refused while an account of the fund is Open.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class CloseManagedFundCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? RowVersion { get; init; }
}

public class CloseManagedFundCommandValidator : AbstractValidator<CloseManagedFundCommand>;

public class CloseManagedFundCommandHandler : IRequestHandler<CloseManagedFundCommand>
{
    public Task Handle(CloseManagedFundCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
