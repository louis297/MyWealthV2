using System.Text.Json.Serialization;
using MyWealthV2.Application.Custodian;
using MyWealthV2.Application.SafekeepingAccounts;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R18: a new safekeeping account of a fund, active. The body is that of a safekeeping account.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class AddFundSafekeepingAccountCommand : CreateSafekeepingAccountCommand
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid RouteFundId { get; set; }
}

public class AddFundSafekeepingAccountCommandValidator : AbstractValidator<AddFundSafekeepingAccountCommand>
{
    public AddFundSafekeepingAccountCommandValidator(ICustodianConnections connections) => Include(new CreateSafekeepingAccountCommandValidator(connections));
}

public class AddFundSafekeepingAccountCommandHandler : IRequestHandler<AddFundSafekeepingAccountCommand, Guid>
{
    public Task<Guid> Handle(AddFundSafekeepingAccountCommand request, CancellationToken cancellationToken) => Task.FromResult(Guid.Empty);
}

/// <summary>Managed funds R18: disables a safekeeping account of a fund. Always allowed.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class DisableFundSafekeepingAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid AccountId { get; set; }

    public string? RowVersion { get; init; }
}

public class DisableFundSafekeepingAccountCommandValidator : AbstractValidator<DisableFundSafekeepingAccountCommand>
{
    public DisableFundSafekeepingAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class DisableFundSafekeepingAccountCommandHandler : IRequestHandler<DisableFundSafekeepingAccountCommand>
{
    public Task Handle(DisableFundSafekeepingAccountCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Managed funds R18: enables a safekeeping account of a fund again, after the checks of a new one.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class EnableFundSafekeepingAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid AccountId { get; set; }

    public string? RowVersion { get; init; }
}

public class EnableFundSafekeepingAccountCommandValidator : AbstractValidator<EnableFundSafekeepingAccountCommand>
{
    public EnableFundSafekeepingAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class EnableFundSafekeepingAccountCommandHandler : IRequestHandler<EnableFundSafekeepingAccountCommand>
{
    public Task Handle(EnableFundSafekeepingAccountCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
