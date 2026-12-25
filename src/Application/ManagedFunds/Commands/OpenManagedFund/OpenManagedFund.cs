using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Commands.OpenManagedFund;

/// <summary>Managed funds R4, R5: opens a fund of the caller's Tenant, with no account.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class OpenManagedFundCommand : IRequest<Guid>
{
    public string? Name { get; init; }

    public string? BaseCurrency { get; init; }

    public DateOnly? StartDate { get; init; }

    public string? SupervisorName { get; init; }

    public string? CustodianName { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public Guid? Id { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public string? Status { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public bool? IsActive { get; init; }
}

public class OpenManagedFundCommandValidator : AbstractValidator<OpenManagedFundCommand>
{
    public OpenManagedFundCommandValidator()
    {
        RuleFor(command => command.Name).FundName();
        RuleFor(command => command.BaseCurrency).NotEmpty();
        RuleFor(command => command.StartDate).NotEmpty();
        RuleFor(command => command.SupervisorName).OptionalFundText("Supervisor name", ManagedFund.SupervisorNameMaxLength);
        RuleFor(command => command.CustodianName).OptionalFundText("Custodian name", ManagedFund.CustodianNameMaxLength);
        RuleFor(command => command.TenantId).Null().WithMessage("TenantId cannot be set.");
        RuleFor(command => command.Id).Null().WithMessage("Id cannot be set.");
        RuleFor(command => command.Status).Null().WithMessage("Status cannot be set.");
        RuleFor(command => command.IsActive).Null().WithMessage("IsActive cannot be set.");
    }
}

public class OpenManagedFundCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time)
    : IRequestHandler<OpenManagedFundCommand, Guid>
{
    public async Task<Guid> Handle(OpenManagedFundCommand request, CancellationToken cancellationToken)
    {
        var tenantId = ManagedFundRules.TenantIdOf(currentUser);
        await ManagedFundRules.EnsureNameIsFreeAsync(db, tenantId, request.Name!, exceptId: null, cancellationToken);
        var currency = catalog.TryGet(request.BaseCurrency!);
        if (currency is null || !currency.IsActive)
        {
            throw ManagedFundRules.Error(
                nameof(OpenManagedFundCommand.BaseCurrency), "Base currency must be an enabled catalog code.");
        }

        var fund = ManagedFundRules.Apply(() => ManagedFund.Open(
            tenantId, request.Name!, currency, request.StartDate!.Value, request.SupervisorName, request.CustodianName,
            DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime)));
        db.ManagedFunds.Add(fund);
        await db.SaveChangesAsync(cancellationToken);
        return fund.PublicId;
    }
}
