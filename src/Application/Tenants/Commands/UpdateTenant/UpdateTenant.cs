using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Broker;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.DueDiligence;
using Microsoft.EntityFrameworkCore;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Tenants.Commands.UpdateTenant;

[Authorize(Policy = Policies.TenantsManage)]
public class UpdateTenantCommand : IRequest
{
    public Guid Id { get; set; }

    public string? Name { get; init; }

    public string? ReportingCurrency { get; init; }

    public IReadOnlyList<string>? AllowedCustodyModes { get; init; }

    /// <summary>Orders R3: a broker connection configured on this host. Omitted or null leaves it as it is.</summary>
    public string? BrokerConnection { get; init; }

    /// <summary>Customer-statement R30: omitted or null leaves the four as they are; sent, it replaces all four.</summary>
    public FirmDetailsInput? FirmDetails { get; init; }

    /// <summary>Due-diligence-decision R24: omitted or null leaves the list; sent, it replaces the list.</summary>
    public IReadOnlyList<RiskRatingInput>? RiskRatings { get; init; }

    /// <summary>Due-diligence-screening R6: omitted or null leaves the settings; sent, it replaces all three.</summary>
    public JsonElement? Screening { get; init; }

    /// <summary>Due-diligence-identity-checks R6: omitted or null gives no connection on a create and leaves the
    /// setting on an update; sent, it replaces it.</summary>
    public JsonElement? IdentityChecks { get; init; }

    /// <summary>Due-diligence-review R30: omitted or null gives both changes and 12 months on a create, and leaves the
    /// settings on an update.</summary>
    public JsonElement? Review { get; init; }

    /// <summary>Advice-assignments R12: omitted or null leaves the settings; sent, it
    /// replaces them, and must have both members.</summary>
    public JsonElement? Advice { get; init; }

    /// <summary>Advice-review R34: omitted or null leaves the settings; sent, it replaces them, and all three members must be in it.</summary>
    public JsonElement? AdviceReview { get; init; }

    /// <summary>Advice-disclosure R30: omitted or null leaves the setting; sent, it must have its one member and nothing else.</summary>
    public JsonElement? Disclosure { get; init; }

    /// <summary>Account-monitoring R30: omitted or null gives the starting settings on a create, and leaves the settings
    /// on an update; sent, it replaces them, and all five members must be in it.</summary>
    public JsonElement? Monitoring { get; init; }

    /// <summary>Due-diligence-file-and-register R11: omitted or null leaves the settings; sent, it replaces them, and both
    /// members must be in it.</summary>
    public JsonElement? RecordKeeping { get; init; }

    /// <summary>Compliance-role R14: <c>{ "reserved" }</c>; omitted or null leaves the setting.</summary>
    public JsonElement? Compliance { get; init; }

    public string? RowVersion { get; init; }

    public string? Code { get; init; }
}

public class UpdateTenantCommandValidator : AbstractValidator<UpdateTenantCommand>
{
    public UpdateTenantCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length is >= 1 and <= 200)
            .WithMessage("Name must be 1 to 200 characters.");
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.Code)
            .Must(code => code is null)
            .WithMessage("Code cannot be changed.");
        RuleFor(command => command.AllowedCustodyModes)
            .MustBeAllowedCustodyModes()
            .When(command => command.AllowedCustodyModes is not null);
        RuleFor(command => command.FirmDetails).MustBeFirmDetails();
        RuleFor(command => command.RiskRatings).MustBeRiskRatings().When(command => command.RiskRatings is not null);
        RuleFor(command => command.Screening).Must(ScreeningRule.IsShape).WithMessage(ScreeningSettings.ShapeMessage);
        RuleFor(command => command.IdentityChecks).Must(IdentityChecksRule.IsShape).WithMessage(Domain.Entities.Tenant.IdentityChecksShapeMessage);
        RuleFor(command => command.Review).Must(ReviewRule.IsShape).WithMessage(ReviewSettings.ShapeMessage);
        RuleFor(command => command.Advice).Must(AdviceRule.IsShape).WithMessage(AdviceSettings.ShapeMessage);
        RuleFor(command => command.AdviceReview).Must(AdviceReviewRule.IsShape).WithMessage(AdviceReviewSettings.ShapeMessage);
        RuleFor(command => command.Disclosure).Must(DisclosureRule.IsShape).WithMessage(DisclosureSettings.ShapeMessage);
        RuleFor(command => command.Monitoring).Must(MonitoringSettingsRule.IsShape).WithMessage(Domain.AccountMonitoring.MonitoringSettings.ShapeMessage);
        RuleFor(command => command.RecordKeeping).Must(RecordKeepingRule.IsShape).WithMessage(RecordKeepingSettings.ShapeMessage);
        RuleFor(command => command.Compliance).Must(ComplianceRule.IsShape).WithMessage(ComplianceRule.ShapeMessage);
    }
}

public class UpdateTenantCommandHandler(
    IApplicationDbContext db,
    ICurrencyCatalog catalog,
    IBrokerConnections brokerConnections,
    IScreeningConnections screeningConnections,
    IIdentityCheckConnections identityCheckConnections)
    : IRequestHandler<UpdateTenantCommand>
{
    public async Task Handle(UpdateTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                     ?? throw new NotFoundException("Tenant", request.Id);

        var expected = Convert.ToBase64String(tenant.RowVersion ?? []);
        if (!string.Equals(expected, request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var name = request.Name!.Trim();
        if (await db.Tenants.AnyAsync(row => row.Id != tenant.Id && row.Name == name, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(UpdateTenantCommand.Name), "Name must be unique.")
            ]);
        }

        tenant.Rename(name);

        if (request.ReportingCurrency is not null)
        {
            if (string.IsNullOrWhiteSpace(request.ReportingCurrency))
            {
                throw new ValidationException([
                    new ValidationFailure(nameof(UpdateTenantCommand.ReportingCurrency),
                        "Reporting currency must be an enabled catalog code.")
                ]);
            }

            var incoming = request.ReportingCurrency.Trim().ToUpperInvariant();
            if (!string.Equals(incoming, tenant.ReportingCurrency, StringComparison.OrdinalIgnoreCase))
            {
                var currency = catalog.TryGet(incoming);
                if (currency is null || !currency.IsActive)
                {
                    throw new ValidationException([
                        new ValidationFailure(nameof(UpdateTenantCommand.ReportingCurrency),
                            "Reporting currency must be an enabled catalog code.")
                    ]);
                }

                tenant.SetReportingCurrency(currency);
            }
        }

        if (request.AllowedCustodyModes is not null)
        {
            tenant.SetAllowedCustodyModes(AllowedCustodyModesRule.Parse(request.AllowedCustodyModes));
        }

        // Orders R3: omitted or null leaves the connection as it is; it cannot be cleared.
        if (request.BrokerConnection is not null)
        {
            BrokerConnectionRule.Ensure(brokerConnections, request.BrokerConnection);
            tenant.SetBrokerConnection(request.BrokerConnection);
        }

        // Customer-statement R30: omitted or null leaves the four as they are; sent, it replaces all four.
        if (request.FirmDetails is not null)
        {
            tenant.SetFirmDetails(FirmDetailsRule.ToFirmDetails(request.FirmDetails));
        }

        // Due-diligence-screening R6: omitted or null leaves the settings; sent, it replaces all three.
        if (ScreeningRule.Parse(request.Screening, screeningConnections) is { } screening)
        {
            tenant.SetScreening(screening);
        }

        // Due-diligence-identity-checks R6: omitted or null leaves the setting; sent, it replaces it.
        if (IdentityChecksRule.Parse(request.IdentityChecks, identityCheckConnections) is { } identityChecks)
        {
            tenant.SetIdentityCheckConnection(identityChecks.Connection);
        }

        // Due-diligence-review R30: omitted or null leaves the settings; sent, it replaces both.
        if (ReviewRule.Parse(request.Review) is { } review)
        {
            tenant.SetReview(review);
        }

        // Advice-assignments R12: omitted or null keeps the settings; sent, it replaces both.
        if (AdviceRule.Parse(request.Advice) is { } advice)
        {
            tenant.SetAdvice(advice);
        }

        // Advice-review R34: omitted or null keeps the settings; sent, it replaces all three.
        if (AdviceReviewRule.Parse(request.AdviceReview) is { } adviceReview)
        {
            tenant.SetAdviceReview(adviceReview);
        }

        // Advice-disclosure R30: omitted or null keeps the setting; sent, it replaces it.
        if (DisclosureRule.Parse(request.Disclosure) is { } disclosure)
        {
            tenant.SetDisclosure(disclosure);
        }

        // Account-monitoring R30: omitted or null keeps the starting value or the settings; sent, it replaces them.
        if (MonitoringSettingsRule.Parse(request.Monitoring) is { } monitoring)
        {
            tenant.SetMonitoring(monitoring);
        }

        // Due-diligence-file-and-register R11: omitted or null leaves the settings; sent, it replaces both numbers.
        if (RecordKeepingRule.Parse(request.RecordKeeping) is { } recordKeeping)
        {
            tenant.SetRecordKeeping(recordKeeping);
        }

        // Compliance-role R14, R16: omitted or null leaves the setting; true needs an Active officer; false is taken.
        await ComplianceRule.ApplyAsync(db, tenant, ComplianceRule.Parse(request.Compliance), cancellationToken);

        if (request.RiskRatings is null)
        {
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        // Due-diligence-decision R24: the list replaces the stored rows. They are deleted first, since a name may move
        // to another position; the rows were not loaded, so the tenant holds only the new ones.
        tenant.SetRiskRatings(RiskRatingsRule.Parse(request.RiskRatings));
        await db.ExecuteInTransactionAsync(async token =>
        {
            await db.TenantRiskRatings.Where(row => row.TenantId == tenant.Id).ExecuteDeleteAsync(token);
            await db.SaveChangesAsync(token);
        }, cancellationToken);
    }
}
