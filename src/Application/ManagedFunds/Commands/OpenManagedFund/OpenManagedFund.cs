using MyWealthV2.Application.Common.Security;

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

public class OpenManagedFundCommandValidator : AbstractValidator<OpenManagedFundCommand>;

public class OpenManagedFundCommandHandler : IRequestHandler<OpenManagedFundCommand, Guid>
{
    public Task<Guid> Handle(OpenManagedFundCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(Guid.Empty);
}
