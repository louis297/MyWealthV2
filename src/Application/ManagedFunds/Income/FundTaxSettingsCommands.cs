using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R5: states the day from which a fund is a multi-rate PIE, a day after today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StateFundTaxSettingsCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? MultiRatePieFrom { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class StateFundTaxSettingsCommandValidator : AbstractValidator<StateFundTaxSettingsCommand>
{
    public StateFundTaxSettingsCommandValidator()
    {
        RuleFor(command => command.MultiRatePieFrom).NotNull();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class StateFundTaxSettingsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<StateFundTaxSettingsCommand, Guid>
{
    public async Task<Guid> Handle(StateFundTaxSettingsCommand request, CancellationToken cancellationToken)
    {
        var (by, id) = (FundChargeWrites.PersonId(currentUser), Guid.Empty);
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            if (await db.FundTaxSettings.AsNoTracking().SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id, token) is { } stated)
            {
                FundTaxSettingsRules.EnsureNotEnded(stated, UnitPricingSettingsRules.Today(time));
                throw ManagedFundRules.Error(string.Empty, FundTaxSettings.ExistsMessage);
            }

            var (from, now) = (request.MultiRatePieFrom!.Value, time.GetUtcNow());
            var settings = FundTaxSettingsRules.Write(fund, from, time, today => FundTaxSettings.State(fund, from, by, today, now));
            db.FundTaxSettings.Add(settings);
            FundTaxSettingsRules.TouchFund(db, fund);
            id = settings.PublicId;
        }, cancellationToken);
        return id;
    }
}

/// <summary>Fund-income R5: states another day in the place of one that has not come.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeFundTaxSettingsCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? MultiRatePieFrom { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeFundTaxSettingsCommandValidator : AbstractValidator<ChangeFundTaxSettingsCommand>
{
    public ChangeFundTaxSettingsCommandValidator()
    {
        RuleFor(command => command.MultiRatePieFrom).NotNull();
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ChangeFundTaxSettingsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ChangeFundTaxSettingsCommand>
{
    public Task Handle(ChangeFundTaxSettingsCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var settings = await FundTaxSettingsRules.FindAsync(db, fund, token);
            FundTaxSettingsRules.EnsureNotEnded(settings, UnitPricingSettingsRules.Today(time));
            FundChargeWrites.EnsureCurrent(settings.RowVersion, request.RowVersion);
            FundTaxSettingsRules.EnsurePending(settings, UnitPricingSettingsRules.Today(time));
            var (from, now) = (request.MultiRatePieFrom!.Value, time.GetUtcNow());
            if (from > settings.MultiRatePieTo)
            {
                throw ManagedFundRules.Error(nameof(request.MultiRatePieFrom), FundTaxSettings.FirstDayAfterLastMessage);
            }

            FundTaxSettingsRules.Write(fund, from, time, today =>
            {
                settings.Change(fund, from, FundChargeWrites.PersonId(currentUser), today, now);
                return settings;
            });
            FundTaxSettingsRules.TouchFund(db, fund);
        }, cancellationToken);
}

/// <summary>Fund-income R5: deletes the settings of a day that has not come.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteFundTaxSettingsCommand(Guid FundId, Guid? TenantId = null) : IRequest;

public class DeleteFundTaxSettingsCommandValidator : AbstractValidator<DeleteFundTaxSettingsCommand>
{
    public DeleteFundTaxSettingsCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteFundTaxSettingsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DeleteFundTaxSettingsCommand>
{
    public Task Handle(DeleteFundTaxSettingsCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var settings = await FundTaxSettingsRules.FindAsync(db, fund, token);
            FundTaxSettingsRules.EnsureNotEnded(settings, UnitPricingSettingsRules.Today(time));
            FundTaxSettingsRules.EnsurePending(settings, UnitPricingSettingsRules.Today(time));
            db.FundTaxSettings.Remove(settings);
        }, cancellationToken);
}

/// <summary>What the writes of the tax settings share (R5).</summary>
internal static class FundTaxSettingsRules
{
    /// <summary>The tracked settings of the fund, else 404.</summary>
    public static async Task<FundTaxSettings> FindAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken) =>
        await db.FundTaxSettings.SingleOrDefaultAsync(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id, cancellationToken)
        ?? throw new NotFoundException("Fund tax settings", fund.PublicId);

    /// <summary>409 <c>fund_tax_settings_ended</c> once the last PIE day has passed (fund-limits R24).</summary>
    public static void EnsureNotEnded(FundTaxSettings settings, DateOnly today)
    {
        if (settings.HasEnded(today))
        {
            throw new FundTaxSettingsEndedProblem();
        }
    }

    /// <summary>409 <c>fund_tax_settings_in_effect</c> once the day of the settings has come.</summary>
    public static void EnsurePending(FundTaxSettings settings, DateOnly today)
    {
        try
        {
            settings.EnsurePending(today);
        }
        catch (FundTaxSettingsInEffectException)
        {
            throw new FundTaxSettingsInEffectProblem();
        }
    }

    /// <summary>R6: moves the row version of the fund, so that a change of its start day that was checked before this write is refused as
    /// stale and cannot pass the first day of income.</summary>
    public static void TouchFund(IApplicationDbContext db, ManagedFund fund) => db.MarkModified(fund);

    /// <summary>Runs a write of the Domain type for the day <paramref name="from"/> and turns its refusals into the 400s of
    /// §8.2.</summary>
    public static FundTaxSettings Write(ManagedFund fund, DateOnly from, TimeProvider time, Func<DateOnly, FundTaxSettings> write)
    {
        var today = UnitPricingSettingsRules.Today(time);
        return FundTaxSettings.Refusal(fund, from, today) is { } refusal
            ? throw ManagedFundRules.Error(nameof(FundTaxSettings.MultiRatePieFrom), refusal)
            : ManagedFundRules.Apply(() => write(today));
    }
}
