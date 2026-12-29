using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R17: puts a breach on the list that the platform does not measure.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordFundLimitBreachCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Group { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public DateOnly? FirstDay { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class RecordFundLimitBreachCommandValidator : AbstractValidator<RecordFundLimitBreachCommand>
{
    public RecordFundLimitBreachCommandValidator()
    {
        RuleFor(command => command.Group)
            .Must(group => FundLimitBreachRules.Named<FundLimitGroup>(group) is not null)
            .WithMessage("Group must be InvestmentPolicy or PieRequirement.");
        RuleFor(command => command.Title).MustBeAText(nameof(RecordFundLimitBreachCommand.Title), FundLimitBreach.TitleMaxLength);
        RuleFor(command => command.Description).MustBeAText(nameof(RecordFundLimitBreachCommand.Description), FundLimitBreach.DescriptionMaxLength);
        RuleFor(command => command.FirstDay).NotNull().WithMessage(FundLimitBreach.FirstDayMessage);
        this.RefuseTenant(command => command.TenantId);
    }
}

public class RecordFundLimitBreachCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordFundLimitBreachCommand, Guid>
{
    public async Task<Guid> Handle(RecordFundLimitBreachCommand request, CancellationToken cancellationToken)
    {
        var (by, id) = (FundUpdateReleaseRules.PersonOf(currentUser), Guid.Empty);
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var (today, firstDay) = (UnitPricingSettingsRules.Today(time), request.FirstDay!.Value);
            if (firstDay < fund.StartDate || firstDay > today)
            {
                throw ManagedFundRules.Error(nameof(request.FirstDay), FundLimitBreach.FirstDayMessage);
            }

            var netAssetValue = await db.FundValuations.AsNoTracking()
                .Where(row => row.ManagedFundId == fund.Id && row.Date == firstDay)
                .Select(row => (decimal?)row.NetAssetValue)
                .SingleOrDefaultAsync(token);
            var breach = FundLimitBreach.Record(
                fund, FundLimitBreachRules.Named<FundLimitGroup>(request.Group)!.Value, request.Title!, request.Description!, firstDay, netAssetValue, by.Id,
                by.Name, today, time.GetUtcNow());
            db.FundLimitBreaches.Add(breach);
            id = breach.PublicId;
        }, cancellationToken, requireOpen: false);
        return id;
    }
}

/// <summary>Fund-limits R17: the last day of a recorded breach.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class EndFundLimitBreachCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The breach from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid BreachId { get; set; }

    public DateOnly? LastDay { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class EndFundLimitBreachCommandValidator : AbstractValidator<EndFundLimitBreachCommand>
{
    public EndFundLimitBreachCommandValidator()
    {
        RuleFor(command => command.LastDay).NotNull().WithMessage(FundLimitBreach.LastDayMessage);
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class EndFundLimitBreachCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<EndFundLimitBreachCommand>
{
    public Task Handle(EndFundLimitBreachCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var breach = await FundLimitBreachRules.FindAsync(db, fund, request.BreachId, token);
            FundChargeWrites.EnsureCurrent(breach.RowVersion, request.RowVersion);
            FundLimitBreachRules.Refuse(breach.EndRefusal);
            var (today, lastDay) = (UnitPricingSettingsRules.Today(time), request.LastDay!.Value);
            if (!breach.CanEndOn(lastDay, today))
            {
                throw ManagedFundRules.Error(nameof(request.LastDay), FundLimitBreach.LastDayMessage);
            }

            breach.EndByPerson(lastDay, today);
        }, cancellationToken, requireOpen: false);
}

/// <summary>Fund-limits R17: a person was wrong to record the breach. It is kept with the reason, and counts nowhere.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawFundLimitBreachCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The breach from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid BreachId { get; set; }

    public string? Reason { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class WithdrawFundLimitBreachCommandValidator : AbstractValidator<WithdrawFundLimitBreachCommand>
{
    public WithdrawFundLimitBreachCommandValidator()
    {
        RuleFor(command => command.Reason).MustBeAText(nameof(WithdrawFundLimitBreachCommand.Reason), FundLimitBreach.WithdrawnReasonMaxLength);
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class WithdrawFundLimitBreachCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WithdrawFundLimitBreachCommand>
{
    public Task Handle(WithdrawFundLimitBreachCommand request, CancellationToken cancellationToken)
    {
        var by = FundUpdateReleaseRules.PersonOf(currentUser);
        return FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var breach = await FundLimitBreachRules.FindAsync(db, fund, request.BreachId, token);
            FundChargeWrites.EnsureCurrent(breach.RowVersion, request.RowVersion);
            FundLimitBreachRules.Refuse(breach.WithdrawRefusal);
            breach.Withdraw(request.Reason!, by.Id, by.Name, time.GetUtcNow());
        }, cancellationToken, requireOpen: false);
    }
}

/// <summary>What the writes of a limit breach share (docs/features/fund-limits.md R17, R18).</summary>
internal static class FundLimitBreachRules
{
    /// <summary>The tracked breach of the fund with its assessments, else 404.</summary>
    public static async Task<FundLimitBreach> FindAsync(IApplicationDbContext db, ManagedFund fund, Guid breachId, CancellationToken cancellationToken) =>
        await db.FundLimitBreaches.Include(row => row.Assessments).SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == breachId, cancellationToken)
        ?? throw new NotFoundException("Limit breach", breachId);

    /// <summary>400 under the empty <c>errors</c> key for a breach that does not take the write.</summary>
    public static void Refuse(string? refusal)
    {
        if (refusal is not null)
        {
            throw ManagedFundRules.Error(string.Empty, refusal);
        }
    }

    /// <summary>The value with exactly this name; <c>null</c> for any other text.</summary>
    public static TEnum? Named<TEnum>(string? name)
        where TEnum : struct, Enum
    {
        foreach (var value in Enum.GetValues<TEnum>())
        {
            if (value.ToString() == name)
            {
                return value;
            }
        }

        return null;
    }

    public static IRuleBuilderOptions<T, string?> MustBeAText<T>(this IRuleBuilder<T, string?> rule, string field, int maxLength) =>
        rule.Must(text => FundLimitText.Is(text, maxLength)).WithMessage(FundLimitText.Message(field, maxLength));
}
