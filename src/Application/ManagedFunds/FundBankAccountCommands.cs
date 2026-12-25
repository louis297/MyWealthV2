using System.Text.Json.Serialization;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.ClientMoneyAccounts.Commands.CreateClientMoneyAccount;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Custody;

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

public class AddFundBankAccountCommandHandler(IApplicationDbContext db, ICurrencyCatalog catalog)
    : IRequestHandler<AddFundBankAccountCommand, Guid>
{
    public async Task<Guid> Handle(AddFundBankAccountCommand request, CancellationToken cancellationToken)
    {
        var (tenant, fund) = await ManagedFundLookup.FindAsync(db, request.RouteTenantId, request.RouteFundId, cancellationToken);
        if (!tenant.IsActive)
        {
            throw new TargetDisabledException("tenant", tenant.PublicId, "Tenant is disabled",
                "Cannot add a fund bank account while the tenant is disabled. Enable the tenant first.");
        }

        ManagedFundRules.Apply(fund.EnsureOpen);
        return await ClientMoneyAccountWrites.AddAsync(db, catalog, new CustodyPool(tenant.Id, fund.Id), request, cancellationToken);
    }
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

public class DisableFundBankAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<DisableFundBankAccountCommand>
{
    public async Task Handle(DisableFundBankAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await ManagedFundLookup.BankAccountAsync(db, request.TenantId, request.FundId, request.AccountId, cancellationToken);
        await ClientMoneyAccountWrites.DisableAsync(db, row, request.RowVersion, cancellationToken);
    }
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

public class EnableFundBankAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<EnableFundBankAccountCommand>
{
    public async Task Handle(EnableFundBankAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await ManagedFundLookup.BankAccountAsync(db, request.TenantId, request.FundId, request.AccountId, cancellationToken);
        await ClientMoneyAccountWrites.EnableAsync(db, row, request.RowVersion, cancellationToken);
    }
}
