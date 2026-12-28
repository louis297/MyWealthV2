using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R5: writes the whole record of the fund update settings of a fund. What the body leaves out is <c>null</c>, empty or
/// false.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WriteFundUpdateSettingsCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? SchemeName { get; init; }

    public string? Description { get; init; }

    public string? RiskProfileUrl { get; init; }

    public string? OfferRegisterUrl { get; init; }

    public string? CurrencyHedging { get; init; }

    public string? Notes { get; init; }

    public IReadOnlyList<FundKeyPersonBody?>? KeyPersonnel { get; init; }

    public StatedRiskCategoryBody? StatedRiskCategory { get; init; }

    public bool? PreparedUnderActStated { get; init; }

    /// <summary>None on the first write of a fund.</summary>
    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R5).</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public Guid? ManagedFundId { get; init; }

    /// <summary>Refused when present (R5).</summary>
    public Guid? Id { get; init; }

    internal FundUpdateTerms Terms() => new(
        SchemeName, Description, RiskProfileUrl, OfferRegisterUrl, CurrencyHedging, Notes,
        [
            .. (KeyPersonnel ?? []).Select(person => new KeyPersonTerms(
                person?.Name, person?.Position, person?.PositionSince,
                person?.OtherPosition is { } other ? new OtherPositionTerms(other.Title, other.Organisation, other.Months, other.Current) : null))
        ],
        StatedRiskCategory is { } stated ? new StatedRiskTerms(stated.Category, stated.Basis) : null,
        PreparedUnderActStated ?? false);
}

/// <summary>Fund-update R6: one person of the body.</summary>
public sealed record FundKeyPersonBody(string? Name, string? Position, DateOnly? PositionSince, FundOtherPositionBody? OtherPosition);

public sealed record FundOtherPositionBody(string? Title, string? Organisation, decimal? Months, bool? Current);

/// <summary>Fund-update R27.</summary>
public sealed record StatedRiskCategoryBody(decimal? Category, string? Basis);

public class WriteFundUpdateSettingsCommandValidator : AbstractValidator<WriteFundUpdateSettingsCommand>
{
    public WriteFundUpdateSettingsCommandValidator(TimeProvider time)
    {
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in FundUpdateSettings.Refusals(command.Terms(), UnitPricingSettingsRules.Today(time)))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
        this.RefuseTenant(command => command.TenantId);
        RuleFor(command => command.ManagedFundId).Null().WithMessage("ManagedFundId cannot be set.");
        RuleFor(command => command.Id).Null().WithMessage("Id cannot be set.");
    }
}

public class WriteFundUpdateSettingsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WriteFundUpdateSettingsCommand>
{
    public const string FirstWriteMessage = "The fund has no fund update settings yet: send no RowVersion.";
    public const string RowVersionMessage = "RowVersion is required: the fund has fund update settings.";

    public Task Handle(WriteFundUpdateSettingsCommand request, CancellationToken cancellationToken)
    {
        var (by, name) = (FundChargeWrites.PersonId(currentUser), currentUser.Person!.Name);
        return FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var (terms, now, today) = (request.Terms(), time.GetUtcNow(), UnitPricingSettingsRules.Today(time));
            var settings = await db.FundUpdateSettings.Include(row => row.KeyPersonnel).SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id, token);
            if (settings is null)
            {
                if (request.RowVersion is not null)
                {
                    throw ManagedFundRules.Error(nameof(request.RowVersion), FirstWriteMessage);
                }

                db.FundUpdateSettings.Add(FundUpdateSettings.First(fund, terms, by, name, today, now));
                return;
            }

            if (string.IsNullOrEmpty(request.RowVersion))
            {
                throw ManagedFundRules.Error(nameof(request.RowVersion), RowVersionMessage);
            }

            FundChargeWrites.EnsureCurrent(settings.RowVersion, request.RowVersion);
            settings.Write(terms, by, name, today, now);
        }, cancellationToken);
    }
}
