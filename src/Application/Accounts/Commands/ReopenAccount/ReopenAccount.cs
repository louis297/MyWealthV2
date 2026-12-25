using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Accounts.Commands.ReopenAccount;

[Authorize(Policy = Policies.AccountsManage)]
public class ReopenAccountCommand : IRequest
{
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class ReopenAccountCommandValidator : AbstractValidator<ReopenAccountCommand>
{
    public ReopenAccountCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class ReopenAccountCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<ReopenAccountCommand>
{
    public async Task Handle(ReopenAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.Writable(db, currentUser)
                          .SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                      ?? throw new NotFoundException("Account", request.Id);

        var expected = Convert.ToBase64String(account.RowVersion ?? []);
        if (!string.Equals(expected, request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        if (account.ManagedFundId is { } fundId)
        {
            await ReopenFundAccountAsync(account, fundId, cancellationToken);
            return;
        }

        var customer = await db.Users.SingleAsync(
            row => row.Id == account.CustomerId, cancellationToken);
        if (customer.Status == UserStatus.Disabled)
        {
            throw new TargetDisabledException(
                "user",
                customer.PublicId,
                "User is disabled",
                "Cannot reopen an account while the customer is disabled. Enable the customer first.");
        }

        // Due-diligence-file-and-register R7: after the Disabled-Customer check and before the restriction and the gate.
        // An account that is already Open answers as today: a Customer with an end in force has none (R5).
        if (account.Status == AccountStatus.Closed)
        {
            await BusinessRelationships.EnsureNotEndedAsync(db, customer.Id, cancellationToken);
        }

        // Due-diligence-decision R27: a Closed Custodial account takes receipts again once reopened, so it meets the
        // gate; an account that is already Open answers as today.
        if (account.Status == AccountStatus.Closed && account.CustodyMode == CustodyMode.Custodial)
        {
            await CustomerRestrictions.EnsureNotRestrictedAsync(db, customer.Id, "reopen a Custodial account", cancellationToken);
            await DueDiligenceGate.EnsureApprovedAsync(db, customer.Id, cancellationToken);
        }

        account.Reopen();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Managed-funds R14: the fund must be Open. None of the checks of a Customer applies.</summary>
    private Task ReopenFundAccountAsync(Account account, int fundId, CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(async token =>
        {
            var fund = await ManagedFundRules.LockAsync(db, fundId, token);
            ManagedFundRules.Apply(fund.EnsureOpen);
            account.Reopen();
            await db.SaveChangesAsync(token);
        }, cancellationToken);
}
