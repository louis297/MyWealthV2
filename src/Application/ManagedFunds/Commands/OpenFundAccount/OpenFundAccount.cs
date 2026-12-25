using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Commands.OpenFundAccount;

/// <summary>Managed funds R11, R12: opens the account of a fund in one currency.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class OpenFundAccountCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Currency { get; init; }

    /// <summary>Left out, it is the fund's name, a space and the currency code.</summary>
    public string? Name { get; init; }

    /// <summary>Refused when present: the fund's Tenant.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Refused when present: a fund account has no Customer (R10).</summary>
    public Guid? CustomerId { get; init; }

    /// <summary>Refused when present (R11).</summary>
    public string? Type { get; init; }

    /// <summary>Refused when present (R11).</summary>
    public string? CustodyMode { get; init; }

    /// <summary>Refused when present.</summary>
    public string? Status { get; init; }

    /// <summary>Refused when present.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Refused when present: the server draws the reference (client-money-accounts R16).</summary>
    public string? DepositReference { get; init; }
}

public class OpenFundAccountCommandValidator : AbstractValidator<OpenFundAccountCommand>
{
}

public class OpenFundAccountCommandHandler : IRequestHandler<OpenFundAccountCommand, Guid>
{
    public Task<Guid> Handle(OpenFundAccountCommand request, CancellationToken cancellationToken) => Task.FromResult(Guid.Empty);
}
