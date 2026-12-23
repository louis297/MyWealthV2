using System.Text.Json;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using MyWealthV2.Application.Broker;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Tenants.Commands.CreateTenant;

[Authorize(Policy = Policies.TenantsManage)]
public class CreateTenantCommand : IRequest<Guid>
{
    public required string Name { get; init; }

    public required string Code { get; init; }

    public required string ReportingCurrency { get; init; }

    public IReadOnlyList<string>? AllowedCustodyModes { get; init; }

    /// <summary>Orders R3: a broker connection configured on this host, or none.</summary>
    public string? BrokerConnection { get; init; }

    /// <summary>Customer-statement R30: the firm details, or none.</summary>
    public FirmDetailsInput? FirmDetails { get; init; }

    /// <summary>Due-diligence-decision R24: omitted or null gives the starting list.</summary>
    public IReadOnlyList<RiskRatingInput>? RiskRatings { get; init; }

    /// <summary>Due-diligence-screening R6: omitted or null gives no connection, "approval waits" and 30 days.</summary>
    public JsonElement? Screening { get; init; }

    /// <summary>Due-diligence-identity-checks R6: omitted or null gives no connection on a create and leaves the
    /// setting on an update; sent, it replaces it.</summary>
    public JsonElement? IdentityChecks { get; init; }

    /// <summary>Due-diligence-review R30: omitted or null gives both changes and 12 months on a create, and leaves the
    /// settings on an update.</summary>
    public JsonElement? Review { get; init; }

    /// <summary>Advice-assignments R12: omitted or null gives the setting off and 12 months; sent, it
    /// must have both members.</summary>
    public JsonElement? Advice { get; init; }

    /// <summary>Advice-review R34: omitted or null gives the starting values; sent, it must have all three members.</summary>
    public JsonElement? AdviceReview { get; init; }

    /// <summary>Advice-disclosure R30: omitted or null gives the setting off; sent, it must have its one member and nothing else.</summary>
    public JsonElement? Disclosure { get; init; }

    /// <summary>Account-monitoring R30: omitted or null gives the starting settings on a create, and leaves the settings
    /// on an update; sent, it replaces them, and all five members must be in it.</summary>
    public JsonElement? Monitoring { get; init; }

    /// <summary>Due-diligence-file-and-register R11: omitted or null gives 5 years and 30 days on a create, and leaves the
    /// settings on an update; sent, it replaces them, and both members must be in it.</summary>
    public JsonElement? RecordKeeping { get; init; }

    /// <summary>Compliance-role R14: <c>{ "reserved" }</c>; omitted or null leaves the setting.</summary>
    public JsonElement? Compliance { get; init; }
}

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    private static readonly Regex CodePattern = new("^[a-z0-9-]{2,50}$", RegexOptions.CultureInvariant);

    public CreateTenantCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length is >= 1 and <= 200)
            .WithMessage("Name must be 1 to 200 characters.");
        RuleFor(command => command.Code)
            .Must(code =>
            {
                var normalised = code?.Trim().ToLowerInvariant();
                return normalised is not null && CodePattern.IsMatch(normalised);
            })
            .WithMessage("Code must be 2 to 50 characters in [a-z0-9-].");
        RuleFor(command => command.ReportingCurrency).NotEmpty();
        RuleFor(command => command.AllowedCustodyModes).MustBeAllowedCustodyModes();
        RuleFor(command => command.FirmDetails).MustBeFirmDetails();
        RuleFor(command => command.RiskRatings).MustBeRiskRatings().When(command => command.RiskRatings is not null);
        RuleFor(command => command.Screening).Must(ScreeningRule.IsShape).WithMessage(ScreeningSettings.ShapeMessage);
        RuleFor(command => command.IdentityChecks).Must(IdentityChecksRule.IsShape).WithMessage(Tenant.IdentityChecksShapeMessage);
        RuleFor(command => command.Review).Must(ReviewRule.IsShape).WithMessage(ReviewSettings.ShapeMessage);
        RuleFor(command => command.Advice).Must(AdviceRule.IsShape).WithMessage(AdviceSettings.ShapeMessage);
        RuleFor(command => command.AdviceReview).Must(AdviceReviewRule.IsShape).WithMessage(AdviceReviewSettings.ShapeMessage);
        RuleFor(command => command.Disclosure).Must(DisclosureRule.IsShape).WithMessage(DisclosureSettings.ShapeMessage);
        RuleFor(command => command.Monitoring).Must(MonitoringSettingsRule.IsShape).WithMessage(Domain.AccountMonitoring.MonitoringSettings.ShapeMessage);
        RuleFor(command => command.RecordKeeping).Must(RecordKeepingRule.IsShape).WithMessage(RecordKeepingSettings.ShapeMessage);
        RuleFor(command => command.Compliance).Must(ComplianceRule.IsShape).WithMessage(ComplianceRule.ShapeMessage);
    }
}

public class CreateTenantCommandHandler(
    IApplicationDbContext db,
    ICurrencyCatalog catalog,
    IBrokerConnections brokerConnections,
    IScreeningConnections screeningConnections,
    IIdentityCheckConnections identityCheckConnections)
    : IRequestHandler<CreateTenantCommand, Guid>
{
    public async Task<Guid> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var code = request.Code.Trim().ToLowerInvariant();

        var currency = catalog.TryGet(request.ReportingCurrency);
        if (currency is null || !currency.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateTenantCommand.ReportingCurrency),
                    "Reporting currency must be an enabled catalog code.")
            ]);
        }

        BrokerConnectionRule.Ensure(brokerConnections, request.BrokerConnection);
        var screening = ScreeningRule.Parse(request.Screening, screeningConnections);
        var identityChecks = IdentityChecksRule.Parse(request.IdentityChecks, identityCheckConnections);

        if (await db.Tenants.AnyAsync(tenant => tenant.Name == name, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateTenantCommand.Name), "Name must be unique.")
            ]);
        }

        if (await db.Tenants.AnyAsync(tenant => tenant.Code == code, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateTenantCommand.Code), "Code must be unique.")
            ]);
        }

        var tenant = Tenant.Create(name, code, currency);
        tenant.SetAllowedCustodyModes(AllowedCustodyModesRule.Parse(request.AllowedCustodyModes!));
        if (request.BrokerConnection is not null)
        {
            tenant.SetBrokerConnection(request.BrokerConnection);
        }

        if (request.FirmDetails is not null)
        {
            tenant.SetFirmDetails(FirmDetailsRule.ToFirmDetails(request.FirmDetails));
        }

        if (request.RiskRatings is not null)
        {
            tenant.SetRiskRatings(RiskRatingsRule.Parse(request.RiskRatings));
        }

        if (screening is not null)
        {
            tenant.SetScreening(screening);
        }

        if (identityChecks is not null)
        {
            tenant.SetIdentityCheckConnection(identityChecks.Connection);
        }

        if (ReviewRule.Parse(request.Review) is { } review)
        {
            tenant.SetReview(review);
        }

        // Advice-assignments R12: omitted or null keeps the starting values; sent, it replaces both.
        if (AdviceRule.Parse(request.Advice) is { } advice)
        {
            tenant.SetAdvice(advice);
        }

        // Advice-review R34: omitted or null keeps the starting values; sent, it replaces all three.
        if (AdviceReviewRule.Parse(request.AdviceReview) is { } adviceReview)
        {
            tenant.SetAdviceReview(adviceReview);
        }

        // Advice-disclosure R30: omitted or null keeps the starting value; sent, it replaces it.
        if (DisclosureRule.Parse(request.Disclosure) is { } disclosure)
        {
            tenant.SetDisclosure(disclosure);
        }

        // Account-monitoring R30: omitted or null keeps the starting value or the settings; sent, it replaces them.
        if (MonitoringSettingsRule.Parse(request.Monitoring) is { } monitoring)
        {
            tenant.SetMonitoring(monitoring);
        }

        // Due-diligence-file-and-register R11: omitted or null keeps the starting value or the settings; sent, it
        // replaces both numbers.
        if (RecordKeepingRule.Parse(request.RecordKeeping) is { } recordKeeping)
        {
            tenant.SetRecordKeeping(recordKeeping);
        }

        // Compliance-role R16: a new Tenant has no officer, so true is refused and false keeps the starting value.
        await ComplianceRule.ApplyAsync(db, tenant, ComplianceRule.Parse(request.Compliance), cancellationToken);

        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        return tenant.PublicId;
    }
}
