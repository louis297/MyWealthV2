using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Commands.ChangeManagedFund;

/// <summary>Managed funds R6: the whole of the four fields of a fund. Its unit Instrument follows the name (fund-units R5).</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeManagedFundCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Name { get; init; }

    public DateOnly? StartDate { get; init; }

    public string? SupervisorName { get; init; }

    public string? CustodianName { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Refused when present: the base currency never changes (R4, R6).</summary>
    public string? BaseCurrency { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeManagedFundCommandValidator : AbstractValidator<ChangeManagedFundCommand>
{
    public ChangeManagedFundCommandValidator()
    {
        RuleFor(command => command.Name).FundName();
        RuleFor(command => command.StartDate).NotEmpty();
        RuleFor(command => command.SupervisorName).OptionalFundText("Supervisor name", ManagedFund.SupervisorNameMaxLength);
        RuleFor(command => command.CustodianName).OptionalFundText("Custodian name", ManagedFund.CustodianNameMaxLength);
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.BaseCurrency).Null().WithMessage("Base currency cannot change.");
        RuleFor(command => command.TenantId).Null().WithMessage("TenantId cannot be set.");
    }
}

public class ChangeManagedFundCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ChangeManagedFundCommand>
{
    public async Task Handle(ChangeManagedFundCommand request, CancellationToken cancellationToken)
    {
        var fund = await ManagedFundRules.FindOwnAsync(db, currentUser, request.FundId, cancellationToken);
        ManagedFundRules.EnsureCurrent(fund, request.RowVersion);
        ManagedFundRules.Apply(fund.EnsureOpen);
        await ManagedFundRules.EnsureNameIsFreeAsync(db, fund.TenantId, request.Name!, fund.Id, cancellationToken);
        var hasAccount = await db.Accounts.AsNoTracking().AnyAsync(row => row.ManagedFundId == fund.Id, cancellationToken);
        var multiRatePieFrom = await FundTaxSettingsReader.PieDayAsync(db, fund.Id, cancellationToken);
        ManagedFundRules.Apply(() => fund.Change(
            request.Name!, request.StartDate!.Value, request.SupervisorName, request.CustodianName, hasAccount,
            DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime), multiRatePieFrom));
        if (fund.HasUnit)
        {
            var unit = await db.Instruments.SingleAsync(row => row.ManagedFundId == fund.Id, cancellationToken);
            unit.RenameForFund(fund.Name);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
