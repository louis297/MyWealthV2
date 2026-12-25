using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.ManagedFunds.Commands.CloseManagedFund;

/// <summary>Managed funds R7: refused while an account of the fund is Open.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class CloseManagedFundCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? RowVersion { get; init; }
}

public class CloseManagedFundCommandValidator : AbstractValidator<CloseManagedFundCommand>
{
    public CloseManagedFundCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class CloseManagedFundCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<CloseManagedFundCommand>
{
    public async Task Handle(CloseManagedFundCommand request, CancellationToken cancellationToken)
    {
        var fund = await ManagedFundRules.FindOwnAsync(db, currentUser, request.FundId, cancellationToken);
        ManagedFundRules.EnsureCurrent(fund, request.RowVersion);
        await db.ExecuteInTransactionAsync(async token =>
        {
            await db.LockManagedFundAsync(fund.Id, token);
            var hasOpenAccount = await db.Accounts.AsNoTracking()
                .AnyAsync(row => row.ManagedFundId == fund.Id && row.Status == AccountStatus.Open, token);
            ManagedFundRules.Apply(() => fund.Close(hasOpenAccount));
            await db.SaveChangesAsync(token);
        }, cancellationToken);
    }
}
