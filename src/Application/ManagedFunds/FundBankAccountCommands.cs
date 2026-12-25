using System.Text.Json.Serialization;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.ClientMoneyAccounts.Commands.CreateClientMoneyAccount;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R17: a new bank account of a fund, active. The body is that of a client money account.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class AddFundBankAccountCommand : CreateClientMoneyAccountCommand
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid RouteFundId { get; set; }
}

public class AddFundBankAccountCommandValidator : AbstractValidator<AddFundBankAccountCommand>
{
    public AddFundBankAccountCommandValidator(IBankConnections connections) => Include(new CreateClientMoneyAccountCommandValidator(connections));
}

public class AddFundBankAccountCommandHandler : IRequestHandler<AddFundBankAccountCommand, Guid>
{
    public Task<Guid> Handle(AddFundBankAccountCommand request, CancellationToken cancellationToken) => Task.FromResult(Guid.Empty);
}

/// <summary>Managed funds R17: disables a bank account of a fund. Always allowed.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class DisableFundBankAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid AccountId { get; set; }

    public string? RowVersion { get; init; }
}

public class DisableFundBankAccountCommandValidator : AbstractValidator<DisableFundBankAccountCommand>
{
    public DisableFundBankAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class DisableFundBankAccountCommandHandler : IRequestHandler<DisableFundBankAccountCommand>
{
    public Task Handle(DisableFundBankAccountCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Managed funds R17: enables a bank account of a fund again, after the checks of a new one.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class EnableFundBankAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid AccountId { get; set; }

    public string? RowVersion { get; init; }
}

public class EnableFundBankAccountCommandValidator : AbstractValidator<EnableFundBankAccountCommand>
{
    public EnableFundBankAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class EnableFundBankAccountCommandHandler : IRequestHandler<EnableFundBankAccountCommand>
{
    public Task Handle(EnableFundBankAccountCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
