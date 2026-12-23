using System.Text.Json.Serialization;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Tenants;

public sealed class TenantDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Code { get; init; }

    public required string ReportingCurrency { get; init; }

    public required IReadOnlyList<string> AllowedCustodyModes { get; init; }

    /// <summary>Currencies with an active client money account, A–Z (client-money-accounts R23).</summary>
    public required IReadOnlyList<string> ClientMoneyCurrencies { get; init; }

    /// <summary>The broker connection the Tenant's orders go to; null when it has none (orders R3).</summary>
    public required string? BrokerConnection { get; init; }

    /// <summary>The close date of the Tenant, or null when none (period-close R29).</summary>
    public required DateOnly? ClosedThrough { get; init; }

    /// <summary>The firm details, each a string or null (customer-statement R30).</summary>
    public required FirmDetailsDto FirmDetails { get; init; }

    /// <summary>The risk ratings of the firm, in their order (due-diligence-decision R44).</summary>
    public required IReadOnlyList<RiskRatingDto> RiskRatings { get; init; }

    /// <summary>The screening settings with the country of the connection (due-diligence-screening R46).</summary>
    public required TenantScreeningDto Screening { get; init; }

    /// <summary>The identity check connection with its country (due-diligence-identity-checks R35).</summary>
    public required TenantIdentityChecksDto IdentityChecks { get; init; }

    /// <summary>The review settings (due-diligence-review R30, R42).</summary>
    public required TenantReviewDto Review { get; init; }

    /// <summary>The advice settings (advice-assignments R12), for every caller who reads the item.</summary>
    public required TenantAdviceDto Advice { get; init; }

    /// <summary>The advice review settings (advice-review R34, R42), for every caller who reads the item.</summary>
    public required TenantAdviceReviewDto AdviceReview { get; init; }

    /// <summary>The disclosure setting (advice-disclosure R30), for every caller who reads the item.</summary>
    public required TenantDisclosureDto Disclosure { get; init; }

    /// <summary>The monitoring settings (account-monitoring R30, R33): only for a caller who holds <c>tenants.manage</c> or
    /// <c>monitoring-alerts.manage</c>; left out for any other.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TenantMonitoringDto? Monitoring { get; init; }

    /// <summary>The record keeping settings (due-diligence-file-and-register R11), for every caller who reads the item.</summary>
    public required TenantRecordKeepingDto RecordKeeping { get; init; }

    /// <summary>Whether only the compliance officers hold the compliance permissions (compliance-role R14), for every
    /// caller who reads the item.</summary>
    public required TenantComplianceDto Compliance { get; init; }

    public required bool IsActive { get; init; }

    public required string RowVersion { get; init; }

    public required DateTimeOffset Created { get; init; }

    public static TenantDto From(
        Tenant tenant,
        IReadOnlyList<string> clientMoneyCurrencies,
        IScreeningConnections screeningConnections,
        IIdentityCheckConnections identityCheckConnections,
        bool readsMonitoring) => new()
    {
        Id = tenant.PublicId,
        Name = tenant.Name,
        Code = tenant.Code,
        ReportingCurrency = tenant.ReportingCurrency,
        AllowedCustodyModes = tenant.AllowedCustodyModes.Select(mode => mode.ToString()).ToList(),
        ClientMoneyCurrencies = clientMoneyCurrencies,
        BrokerConnection = tenant.BrokerConnection,
        ClosedThrough = tenant.ClosedThrough,
        FirmDetails = FirmDetailsDto.From(tenant.FirmDetails),
        RiskRatings = RiskRatingsRule.ToDto(tenant.RiskRatings),
        Screening = ScreeningRule.ToDto(tenant.Screening, screeningConnections),
        IdentityChecks = IdentityChecksRule.ToDto(tenant.IdentityCheckConnection, identityCheckConnections),
        Review = ReviewRule.ToDto(tenant.Review),
        Advice = AdviceRule.ToDto(tenant.Advice),
        AdviceReview = AdviceReviewRule.ToDto(tenant.AdviceReview),
        Disclosure = DisclosureRule.ToDto(tenant.Disclosure),
        Monitoring = readsMonitoring ? MonitoringSettingsRule.ToDto(tenant.Monitoring) : null,
        RecordKeeping = RecordKeepingRule.ToDto(tenant.RecordKeeping),
        Compliance = ComplianceRule.ToDto(tenant),
        IsActive = tenant.IsActive,
        RowVersion = Convert.ToBase64String(tenant.RowVersion ?? []),
        Created = tenant.Created
    };
}
