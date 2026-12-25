using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Commands.ChangeManagedFund;

/// <summary>Managed funds R6: the whole of the four fields of a fund.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeManagedFundCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Name { get; init; }

    public DateOnly? StartDate { get; init; }

    public string? SupervisorName { get; init; }

    public string? CustodianName { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Refused when present: the base currency never changes (R4, R6).</summary>
    public string? BaseCurrency { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeManagedFundCommandValidator : AbstractValidator<ChangeManagedFundCommand>;

public class ChangeManagedFundCommandHandler : IRequestHandler<ChangeManagedFundCommand>
{
    public Task Handle(ChangeManagedFundCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
