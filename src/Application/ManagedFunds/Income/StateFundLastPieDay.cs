using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-limits R24: states the last day on which a fund is a multi-rate PIE, or takes it away with <c>null</c>, until it has
/// passed.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StateFundLastPieDayCommand : IRequest
{
    private DateOnly? _multiRatePieTo;

    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? MultiRatePieTo
    {
        get => _multiRatePieTo;
        init
        {
            _multiRatePieTo = value;
            MultiRatePieToSent = true;
        }
    }

    /// <summary>True when the body carried <c>multiRatePieTo</c>, a day or <c>null</c>.</summary>
    [JsonIgnore]
    public bool MultiRatePieToSent { get; private init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class StateFundLastPieDayCommandValidator : AbstractValidator<StateFundLastPieDayCommand>
{
    public StateFundLastPieDayCommandValidator()
    {
        RuleFor(command => command.MultiRatePieTo)
            .Must((command, _) => command.MultiRatePieToSent)
            .WithMessage("MultiRatePieTo is required; send null to remove it.");
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class StateFundLastPieDayCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<StateFundLastPieDayCommand>
{
    public Task Handle(StateFundLastPieDayCommand request, CancellationToken cancellationToken)
    {
        var by = FundUpdateReleaseRules.PersonOf(currentUser);
        return FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var today = UnitPricingSettingsRules.Today(time);
            var settings = await FundTaxSettingsRules.FindAsync(db, fund, token);
            FundTaxSettingsRules.EnsureNotEnded(settings, today);
            FundChargeWrites.EnsureCurrent(settings.RowVersion, request.RowVersion);
            if (settings.LastDayRefusal(request.MultiRatePieTo, today) is { } refusal)
            {
                throw ManagedFundRules.Error(nameof(FundTaxSettings.MultiRatePieTo), refusal);
            }

            settings.StateLastDay(request.MultiRatePieTo, by.Id, by.Name, today, time.GetUtcNow());
            FundTaxSettingsRules.TouchFund(db, fund);
        }, cancellationToken);
    }
}
