using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ClientMoneyAccounts.Commands.DisableClientMoneyAccount;

/// <summary>Disables a client money account (R8). Always allowed.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class DisableClientMoneyAccountCommand : IRequest
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class DisableClientMoneyAccountCommandValidator : AbstractValidator<DisableClientMoneyAccountCommand>
{
    public DisableClientMoneyAccountCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class DisableClientMoneyAccountCommandHandler(IApplicationDbContext db)
    : IRequestHandler<DisableClientMoneyAccountCommand>
{
    public async Task Handle(DisableClientMoneyAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await ClientMoneyAccountLookup.FindAsync(db, request.TenantId, request.Id, cancellationToken);
        await ClientMoneyAccountWrites.DisableAsync(db, row, request.RowVersion, cancellationToken);
    }
}
