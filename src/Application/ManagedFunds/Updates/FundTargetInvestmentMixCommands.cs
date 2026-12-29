using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R7 and fund-limits R5: one row of a body, <c>{ category, percent, min, max }</c>.</summary>
public sealed record TargetInvestmentMixRowBody(string? Category, decimal? Percent, decimal? Min = null, decimal? Max = null);

/// <summary>Fund-update R8: adds a target investment mix to a fund: the first one with no first day, and every other from a day after
/// today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class AddFundTargetInvestmentMixCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<TargetInvestmentMixRowBody?>? Rows { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class AddFundTargetInvestmentMixCommandValidator : AbstractValidator<AddFundTargetInvestmentMixCommand>
{
    public AddFundTargetInvestmentMixCommandValidator()
    {
        RuleFor(command => command.Rows).MustBeATargetMix();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class AddFundTargetInvestmentMixCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<AddFundTargetInvestmentMixCommand, Guid>
{
    public async Task<Guid> Handle(AddFundTargetInvestmentMixCommand request, CancellationToken cancellationToken)
    {
        var (by, id) = (FundChargeWrites.PersonId(currentUser), Guid.Empty);
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var (rows, now, today) = (FundTargetInvestmentMixRules.Rows(request.Rows), time.GetUtcNow(), UnitPricingSettingsRules.Today(time));
            FundTargetInvestmentMix mix;
            if (await db.FundTargetInvestmentMixes.AsNoTracking().AnyAsync(row => row.ManagedFundId == fund.Id, token))
            {
                var from = await FundTargetInvestmentMixRules.FirstDayAsync(db, fund, request.EffectiveFrom, today, exceptId: null, token);
                mix = FundTargetInvestmentMix.From(fund, from, rows, by, today, now);
            }
            else if (request.EffectiveFrom is null)
            {
                mix = FundTargetInvestmentMix.First(fund, rows, by, now);
            }
            else
            {
                throw ManagedFundRules.Error(nameof(request.EffectiveFrom), FundTargetInvestmentMix.FirstRowMessage);
            }

            db.FundTargetInvestmentMixes.Add(mix);
            id = mix.PublicId;
        }, cancellationToken);
        return id;
    }
}

/// <summary>Fund-update R8: replaces the whole of a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeFundTargetInvestmentMixCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The row from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid MixId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<TargetInvestmentMixRowBody?>? Rows { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeFundTargetInvestmentMixCommandValidator : AbstractValidator<ChangeFundTargetInvestmentMixCommand>
{
    public ChangeFundTargetInvestmentMixCommandValidator()
    {
        RuleFor(command => command.Rows).MustBeATargetMix();
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ChangeFundTargetInvestmentMixCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ChangeFundTargetInvestmentMixCommand>
{
    public Task Handle(ChangeFundTargetInvestmentMixCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var mix = await FundTargetInvestmentMixRules.FindAsync(db, fund, request.MixId, token);
            FundChargeWrites.EnsureCurrent(mix.RowVersion, request.RowVersion);
            var today = UnitPricingSettingsRules.Today(time);
            FundTargetInvestmentMixRules.EnsurePending(mix, today);
            var from = await FundTargetInvestmentMixRules.FirstDayAsync(db, fund, request.EffectiveFrom, today, mix.Id, token);
            mix.Change(from, FundTargetInvestmentMixRules.Rows(request.Rows), today);

            // A change of the rows alone is a change of the mix too: its row version moves with it.
            db.MarkModified(mix);
        }, cancellationToken);
}

/// <summary>Fund-update R8: deletes a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteFundTargetInvestmentMixCommand(Guid FundId, Guid MixId, Guid? TenantId = null) : IRequest;

public class DeleteFundTargetInvestmentMixCommandValidator : AbstractValidator<DeleteFundTargetInvestmentMixCommand>
{
    public DeleteFundTargetInvestmentMixCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteFundTargetInvestmentMixCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DeleteFundTargetInvestmentMixCommand>
{
    public Task Handle(DeleteFundTargetInvestmentMixCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var mix = await FundTargetInvestmentMixRules.FindAsync(db, fund, request.MixId, token);
            FundTargetInvestmentMixRules.EnsurePending(mix, UnitPricingSettingsRules.Today(time));
            db.FundTargetInvestmentMixes.Remove(mix);
        }, cancellationToken);
}

/// <summary>What the writes of a target investment mix share (docs/features/fund-update.md R7, R8).</summary>
internal static class FundTargetInvestmentMixRules
{
    public const string DateTakenMessage = "The fund already has a target investment mix from this date.";

    /// <summary>R7, and fund-limits R5: 400 <c>errors.Rows</c> with the reason of the Domain.</summary>
    public static void MustBeATargetMix<T>(this IRuleBuilder<T, IReadOnlyList<TargetInvestmentMixRowBody?>?> rule) => rule.Custom((rows, context) =>
    {
        if (FundTargetInvestmentMix.Refusal(Rows(rows)) is { } refusal)
        {
            context.AddFailure(refusal);
        }
    });

    /// <summary>The rows as the Domain takes them. A category that is not one of the nine by its exact name, and a percentage that is
    /// missing, become values that the Domain refuses.</summary>
    public static IReadOnlyList<TargetMixRowInput> Rows(IReadOnlyList<TargetInvestmentMixRowBody?>? rows) =>
    [
        .. (rows ?? []).Select(row => new TargetMixRowInput(
            Enum.GetValues<AssetCategory>().FirstOrDefault(category => category.ToString() == row?.Category), row?.Percent ?? -1m, row?.Min, row?.Max))
    ];

    /// <summary>The tracked row <paramref name="mixId"/> of the fund with its parts, else 404.</summary>
    public static async Task<FundTargetInvestmentMix> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid mixId, CancellationToken cancellationToken) =>
        await db.FundTargetInvestmentMixes.Include(row => row.Rows).SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == mixId, cancellationToken)
        ?? throw new NotFoundException("Target investment mix", mixId);

    /// <summary>409 <c>target_investment_mix_in_effect</c> for a row that has reached its first day.</summary>
    public static void EnsurePending(FundTargetInvestmentMix mix, DateOnly today)
    {
        if (mix.IsInEffect(today))
        {
            throw new TargetInvestmentMixInEffectProblem();
        }
    }

    /// <summary>R8: the first day of a row that is not the first of the fund: after today, and of no other row.</summary>
    public static async Task<DateOnly> FirstDayAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly? effectiveFrom, DateOnly today, int? exceptId, CancellationToken cancellationToken)
    {
        if (effectiveFrom is not { } from || from <= today)
        {
            throw ManagedFundRules.Error(nameof(FundTargetInvestmentMix.EffectiveFrom), FundTargetInvestmentMix.EffectiveFromMessage);
        }

        return await db.FundTargetInvestmentMixes.AsNoTracking().AnyAsync(
            row => row.ManagedFundId == fund.Id && row.EffectiveFrom == from && row.Id != (exceptId ?? 0), cancellationToken)
            ? throw ManagedFundRules.Error(nameof(FundTargetInvestmentMix.EffectiveFrom), DateTakenMessage)
            : from;
    }
}
