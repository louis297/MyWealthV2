using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Commands.ReopenManagedFund;

/// <summary>Managed funds R7: an Open fund stays as it is.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReopenManagedFundCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? RowVersion { get; init; }
}

public class ReopenManagedFundCommandValidator : AbstractValidator<ReopenManagedFundCommand>;

public class ReopenManagedFundCommandHandler : IRequestHandler<ReopenManagedFundCommand>
{
    public Task Handle(ReopenManagedFundCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
