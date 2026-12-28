using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-tax-statements R7: writes the IRD number of a fund on its tax settings, or removes it with <c>null</c>. Pending or in
/// effect, and for a Closed fund too: the number is no part of what the settings state.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class SetFundIrdNumberCommand : IRequest
{
    private string? _irdNumber;

    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? IrdNumber
    {
        get => _irdNumber;
        init
        {
            _irdNumber = value;
            IrdNumberSent = true;
        }
    }

    /// <summary>True when the body carried <c>irdNumber</c>, a text or <c>null</c>.</summary>
    [JsonIgnore]
    public bool IrdNumberSent { get; private init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }

    /// <summary>R6: the host logs a command with its text, so the text has no number.</summary>
    public override string ToString() => $"{nameof(SetFundIrdNumberCommand)} {{ FundId = {FundId} }}";
}

public class SetFundIrdNumberCommandValidator : AbstractValidator<SetFundIrdNumberCommand>
{
    public SetFundIrdNumberCommandValidator()
    {
        RuleFor(command => command.IrdNumber)
            .Must((command, _) => command.IrdNumberSent)
            .WithMessage("IrdNumber is required; send null to remove it.");
        RuleFor(command => command.IrdNumber).MustBeAnIrdNumber().When(command => command.IrdNumber is not null);
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class SetFundIrdNumberCommandHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<SetFundIrdNumberCommand>
{
    public Task Handle(SetFundIrdNumberCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var settings = await FundTaxSettingsRules.FindAsync(db, fund, token);
            FundChargeWrites.EnsureCurrent(settings.RowVersion, request.RowVersion);
            settings.SetIrdNumber(IrdNumber.TryParse(request.IrdNumber));
        }, cancellationToken, requireOpen: false);
}
