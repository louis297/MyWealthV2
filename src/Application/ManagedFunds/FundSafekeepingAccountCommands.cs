using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Custodian;
using MyWealthV2.Application.SafekeepingAccounts;
using MyWealthV2.Domain.Custody;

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

public class AddFundSafekeepingAccountCommandHandler(IApplicationDbContext db, ICurrencyCatalog catalog)
    : IRequestHandler<AddFundSafekeepingAccountCommand, Guid>
{
    public async Task<Guid> Handle(AddFundSafekeepingAccountCommand request, CancellationToken cancellationToken)
    {
        var (tenant, fund) = await ManagedFundLookup.FindAsync(db, request.RouteTenantId, request.RouteFundId, cancellationToken);
        if (!tenant.IsActive)
        {
            throw new TargetDisabledException("tenant", tenant.PublicId, "Tenant is disabled",
                "Cannot add a fund safekeeping account while the tenant is disabled. Enable the tenant first.");
        }

        ManagedFundRules.Apply(fund.EnsureOpen);
        return await SafekeepingAccountWrites.AddAsync(db, catalog, new CustodyPool(tenant.Id, fund.Id), request, cancellationToken);
    }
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

public class DisableFundSafekeepingAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<DisableFundSafekeepingAccountCommand>
{
    public async Task Handle(DisableFundSafekeepingAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await ManagedFundLookup.SafekeepingAccountAsync(db, request.TenantId, request.FundId, request.AccountId, cancellationToken);
        await SafekeepingAccountWrites.DisableAsync(db, row, request.RowVersion, cancellationToken);
    }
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

public class EnableFundSafekeepingAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<EnableFundSafekeepingAccountCommand>
{
    public async Task Handle(EnableFundSafekeepingAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await ManagedFundLookup.SafekeepingAccountAsync(db, request.TenantId, request.FundId, request.AccountId, cancellationToken);
        await SafekeepingAccountWrites.EnableAsync(db, row, request.RowVersion, cancellationToken);
    }
}
