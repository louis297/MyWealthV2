using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

public class Tenant : BaseAuditableEntity
{
    /// <summary>Period-close R8: a note that is present is 1 to 200 characters once trimmed.</summary>
    public const string NoteLengthMessage = "note must be 1 to 200 characters.";

    /// <summary>Due-diligence-identity-checks R6.</summary>
    public const string IdentityChecksShapeMessage = "IdentityChecks must give a connection or null.";

    private readonly List<TenantRiskRating> _riskRatingRows = [];

    private Tenant()
    {
    }

    public Guid PublicId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string ReportingCurrency { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public bool AllowsExternalAccounts { get; private set; }

    public bool AllowsCustodialAccounts { get; private set; }

    /// <summary>Compliance-role R14: whether only the compliance officers of the Tenant hold the compliance permissions.</summary>
    public bool ComplianceReserved { get; private set; }

    /// <summary>The configured broker connection the Tenant's orders go to, or null (orders R3).</summary>
    public string? BrokerConnection { get; private set; }

    /// <summary>Period-close R4: the close date of the Tenant, or none.</summary>
    public DateOnly? ClosedThrough { get; private set; }

    /// <summary>Customer-statement R29: the name a document prints for the firm, or none.</summary>
    public string? FirmName { get; private set; }

    /// <summary>Customer-statement R29: the address a document prints, lines separated by a line feed, or none.</summary>
    public string? FirmAddress { get; private set; }

    /// <summary>Customer-statement R29: the contact line a document prints, or none.</summary>
    public string? FirmContact { get; private set; }

    /// <summary>Customer-statement R29: one free line a document prints, or none.</summary>
    public string? FirmNote { get; private set; }

    /// <summary>Customer-statement R29: the four firm details together.</summary>
    public FirmDetails FirmDetails => new(FirmName, FirmAddress, FirmContact, FirmNote);

    /// <summary>Due-diligence-screening R6: the screening connection of the firm, or none.</summary>
    public string? ScreeningConnection { get; private set; }

    /// <summary>Due-diligence-screening R6, R34: whether an approval waits for a screening answer.</summary>
    public bool ScreeningApprovalWaits { get; private set; }

    /// <summary>Due-diligence-screening R6, R13: how often an approved record is screened again, or never.</summary>
    public int? ScreeningRepeatDays { get; private set; }

    /// <summary>Due-diligence-screening R6: the screening settings of the firm.</summary>
    public ScreeningSettings Screening => new(ScreeningConnection, ScreeningApprovalWaits, ScreeningRepeatDays);

    /// <summary>Due-diligence-identity-checks R6: the identity check connection of the firm, or none.</summary>
    public string? IdentityCheckConnection { get; private set; }

    /// <summary>Due-diligence-review R30: whether the firm names a change of the tax residency as a reason.</summary>
    public bool ReviewTaxResidencyChanged { get; private set; }

    /// <summary>Due-diligence-review R30: whether the firm names a bank account in another name as a reason.</summary>
    public bool ReviewBankAccountName { get; private set; }

    /// <summary>Due-diligence-review R10, R30: the months to the next review of a record at the enhanced level, or none.</summary>
    public int? ReviewEnhancedMonths { get; private set; }

    /// <summary>Due-diligence-review R30: the review settings of the firm.</summary>
    public ReviewSettings Review => new(ReviewTaxResidencyChanged, ReviewBankAccountName, ReviewEnhancedMonths);

    /// <summary>Advice-assignments R12: whether a portfolio is assigned only on advice.</summary>
    public bool AssignmentNeedsAdvice { get; private set; }

    /// <summary>Advice-assignments R12, R13: how many months old the advice of an assignment may be.</summary>
    public int AdviceMonths { get; private set; }

    /// <summary>Advice-assignments R12: the advice settings of the firm.</summary>
    public AdviceSettings Advice => AdviceSettings.Create(AssignmentNeedsAdvice, AdviceMonths);

    /// <summary>Advice-disclosure R30: whether an advice record is given only after the disclosure of the first stage.</summary>
    public bool AdviceNeedsDisclosure { get; private set; }

    /// <summary>Advice-disclosure R30: the disclosure setting of the firm.</summary>
    public DisclosureSettings Disclosure => new(AdviceNeedsDisclosure);

    /// <summary>Advice-review R11, R34: after how many months advice is due for review, or none.</summary>
    public int? AdviceReviewMonths { get; private set; }

    /// <summary>Advice-review R14, R34: after how many months a risk profile is asked again, or none.</summary>
    public int? RiskProfileReviewMonths { get; private set; }

    /// <summary>Advice-review R12, R34: whether the firm names a fact find that was written again after the advice.</summary>
    public bool AdviceReviewFactFindChanged { get; private set; }

    /// <summary>Advice-review R13, R34: whether the firm names a risk profile that is another one than the advice rests on.</summary>
    public bool AdviceReviewRiskProfileChanged { get; private set; }

    /// <summary>Advice-review R16, R34: whether the firm names a change of the risk profiles a portfolio suits.</summary>
    public bool AdviceReviewSuitedProfilesChanged { get; private set; }

    /// <summary>Advice-review R17, R34: whether the firm names a change of the target weights of a portfolio.</summary>
    public bool AdviceReviewPortfolioWeightsChanged { get; private set; }

    /// <summary>Advice-review R18, R34: whether the firm names an assignment that has no advice line.</summary>
    public bool AdviceReviewAssignedWithoutAdvice { get; private set; }

    /// <summary>Advice-review R34: the advice review settings of the firm.</summary>
    public AdviceReviewSettings AdviceReview => AdviceReviewSettings.Create(
        AdviceReviewMonths,
        RiskProfileReviewMonths,
        [.. AdviceReviewSettings.NamedKinds.Where(NamesInAdviceReview)]);

    private bool NamesInAdviceReview(AdviceReviewReasonKind kind) => kind switch
    {
        AdviceReviewReasonKind.FactFindChanged => AdviceReviewFactFindChanged,
        AdviceReviewReasonKind.RiskProfileChanged => AdviceReviewRiskProfileChanged,
        AdviceReviewReasonKind.SuitedProfilesChanged => AdviceReviewSuitedProfilesChanged,
        AdviceReviewReasonKind.PortfolioWeightsChanged => AdviceReviewPortfolioWeightsChanged,
        AdviceReviewReasonKind.AssignedWithoutAdvice => AdviceReviewAssignedWithoutAdvice,
        _ => false
    };

    /// <summary>Account-monitoring R30: the stored monitoring settings, in a table of their own; none for a Tenant whose
    /// row was written outside the Domain and the script.</summary>
    public TenantMonitoringSettings? MonitoringRow { get; private set; }

    /// <summary>Account-monitoring R30: the monitoring settings of the firm.</summary>
    public MonitoringSettings Monitoring => MonitoringRow?.Settings ?? MonitoringSettings.Starting;

    /// <summary>Due-diligence-file-and-register R11: the stored record keeping settings, in a table of their own; none for
    /// a Tenant whose row was written outside the Domain and the script.</summary>
    public TenantRecordKeepingSettings? RecordKeepingRow { get; private set; }

    /// <summary>Due-diligence-file-and-register R11: the record keeping settings of the firm.</summary>
    public RecordKeepingSettings RecordKeeping => RecordKeepingRow?.Settings ?? RecordKeepingSettings.Starting;

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Due-diligence-decision R23: the stored rows of the risk ratings, in their order.</summary>
    public IReadOnlyList<TenantRiskRating> RiskRatingRows => _riskRatingRows;

    /// <summary>Due-diligence-decision R23: the risk ratings of the firm, in their order.</summary>
    public IReadOnlyList<RiskRating> RiskRatings =>
        _riskRatingRows.OrderBy(row => row.Position).Select(row => row.Rating).ToList();

    public static Tenant Create(string name, string code, Currency reportingCurrency, Guid? publicId = null)
    {
        EnsureReportingCurrency(reportingCurrency);

        var tenant = new Tenant
        {
            Name = name,
            Code = code,
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true,
            AllowsExternalAccounts = true,
            AllowsCustodialAccounts = true,
            ReportingCurrency = reportingCurrency.Code
        };
        tenant.SetRiskRatings(RiskRating.StartingList);
        tenant.SetScreening(ScreeningSettings.Starting);
        tenant.SetReview(ReviewSettings.Starting);
        tenant.SetAdvice(AdviceSettings.Starting);
        tenant.SetAdviceReview(AdviceReviewSettings.Starting);
        tenant.SetMonitoring(MonitoringSettings.Starting);
        tenant.SetRecordKeeping(RecordKeepingSettings.Starting);
        tenant.AddDomainEvent(new TenantCreated(tenant));
        return tenant;
    }

    /// <summary>Compliance-role R16: reserves compliance, once the Tenant has an Active ComplianceOfficer.</summary>
    public void ReserveCompliance(bool hasActiveOfficer)
    {
        if (!hasActiveOfficer)
        {
            throw new DomainException(ReserveComplianceMessage);
        }

        ComplianceReserved = true;
    }

    /// <summary>Compliance-role R16: the sentence of the refusal.</summary>
    public const string ReserveComplianceMessage =
        "Compliance can be reserved once the tenant has an active compliance officer.";

    /// <summary>Compliance-role R16: stops reserving compliance; always taken.</summary>
    public void ReleaseCompliance()
    {
        ComplianceReserved = false;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Name is required.");
        }

        Name = name;
    }

    /// <summary>Customer-statement R30: replaces all four firm details. No event.</summary>
    public void SetFirmDetails(FirmDetails details)
    {
        FirmName = details.Name;
        FirmAddress = details.Address;
        FirmContact = details.Contact;
        FirmNote = details.Note;
    }

    /// <summary>
    /// Due-diligence-decision R23, R24: replaces the risk ratings with <paramref name="ratings"/>, each name trimmed.
    /// Refuses a list of 0 or more than 10, a name that is empty, longer than 50 or used twice without regard to case,
    /// and a band that is not defined.
    /// </summary>
    public void SetRiskRatings(IReadOnlyList<RiskRating> ratings)
    {
        var clean = RiskRating.Clean(ratings) ?? throw new DomainException(RiskRating.ListMessage);
        _riskRatingRows.Clear();
        _riskRatingRows.AddRange(clean.Select((rating, position) => TenantRiskRating.Create(position, rating)));
    }

    /// <summary>Due-diligence-decision R25: the rating of the list named <paramref name="name"/>, trimmed and without
    /// regard to case, or null.</summary>
    public RiskRating? RiskRatingNamed(string? name) =>
        name?.Trim() is { Length: > 0 } trimmed
            ? RiskRatings.FirstOrDefault(rating => string.Equals(rating.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            : null;

    public void SetReportingCurrency(Currency currency)
    {
        EnsureReportingCurrency(currency);
        ReportingCurrency = currency.Code;
    }

    public void Enable()
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;
        AddDomainEvent(new TenantEnabled(this));
    }

    public void Disable()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        AddDomainEvent(new TenantDisabled(this));
    }

    /// <summary>Orders R3: names the broker connection new orders of the Tenant go to. It cannot be cleared.</summary>
    public void SetBrokerConnection(string name)
    {
        if (!ValueObjects.BankConnectionName.IsValid(name))
        {
            throw new DomainException("A broker connection name is 1 to 50 characters: a lower-case letter, then lower-case letters, digits and hyphens.");
        }

        BrokerConnection = name;
    }

    /// <summary>Due-diligence-screening R6: the three settings, replaced together.</summary>
    public void SetScreening(ScreeningSettings settings)
    {
        var checkedSettings = ScreeningSettings.Create(settings.Connection, settings.ApprovalWaits, settings.RepeatDays);
        ScreeningConnection = checkedSettings.Connection;
        ScreeningApprovalWaits = checkedSettings.ApprovalWaits;
        ScreeningRepeatDays = checkedSettings.RepeatDays;
    }

    /// <summary>Due-diligence-identity-checks R6: names the identity check connection of the firm, or none.</summary>
    public void SetIdentityCheckConnection(string? name)
    {
        if (name is not null && !BankConnectionName.IsValid(name))
        {
            throw new DomainException(IdentityChecksShapeMessage);
        }

        IdentityCheckConnection = name;
    }

    /// <summary>Due-diligence-file-and-register R11: both numbers, replaced together.</summary>
    public void SetRecordKeeping(RecordKeepingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (RecordKeepingRow is null)
        {
            RecordKeepingRow = TenantRecordKeepingSettings.From(settings);
        }
        else
        {
            RecordKeepingRow.Apply(settings);
        }
    }

    /// <summary>Account-monitoring R30: the rules and their numbers, replaced together.</summary>
    public void SetMonitoring(MonitoringSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (MonitoringRow is null)
        {
            MonitoringRow = TenantMonitoringSettings.From(settings);
        }
        else
        {
            MonitoringRow.Apply(settings);
        }
    }

    /// <summary>Due-diligence-review R30: the changes and the months, replaced together.</summary>
    public void SetReview(ReviewSettings settings)
    {
        var checkedSettings = ReviewSettings.Create(settings.Changes, settings.EnhancedReviewMonths);
        ReviewTaxResidencyChanged = checkedSettings.NamesTaxResidencyChanged;
        ReviewBankAccountName = checkedSettings.NamesBankAccountName;
        ReviewEnhancedMonths = checkedSettings.EnhancedReviewMonths;
    }

    /// <summary>Advice-assignments R12: both settings, replaced together.</summary>
    public void SetAdvice(AdviceSettings settings)
    {
        AssignmentNeedsAdvice = settings.AssignmentNeedsAdvice;
        AdviceMonths = settings.AdviceMonths;
    }

    /// <summary>Advice-disclosure R30: replaces the setting. It changes no advice record and no line, and raises no event.</summary>
    public void SetDisclosure(DisclosureSettings settings) => AdviceNeedsDisclosure = settings.AdviceNeedsDisclosure;

    /// <summary>Advice-review R34: the two numbers and the names, replaced together. It starts no check and raises no event.</summary>
    public void SetAdviceReview(AdviceReviewSettings settings)
    {
        AdviceReviewMonths = settings.ReviewMonths;
        RiskProfileReviewMonths = settings.RiskProfileMonths;
        AdviceReviewFactFindChanged = settings.Names(AdviceReviewReasonKind.FactFindChanged);
        AdviceReviewRiskProfileChanged = settings.Names(AdviceReviewReasonKind.RiskProfileChanged);
        AdviceReviewSuitedProfilesChanged = settings.Names(AdviceReviewReasonKind.SuitedProfilesChanged);
        AdviceReviewPortfolioWeightsChanged = settings.Names(AdviceReviewReasonKind.PortfolioWeightsChanged);
        AdviceReviewAssignedWithoutAdvice = settings.Names(AdviceReviewReasonKind.AssignedWithoutAdvice);
    }

    /// <summary>
    /// Period-close R7, R8, R9: moves the close date to <paramref name="closedThrough"/>, a date or none, and returns
    /// the record of the change. A later date, or any date when there is none, is a close; an earlier date, or none,
    /// is a reopening and needs a note. Throws <see cref="CloseDateChangeException"/> for the same value, a date after
    /// <paramref name="lastFinalDay"/>, a reopening to before <paramref name="storedThrough"/> or to none while it is set
    /// (closed-day-valuations R15: the latest valued-through date of the Tenant's External accounts), a reopening without
    /// a note, and a note that is blank or longer than 200. A close does not read <paramref name="storedThrough"/>.
    /// Fund-units R39: a close on or after the day of <paramref name="unsettledPrice"/> is refused too; a reopening does not
    /// read it.
    /// </summary>
    public CloseDateChange ChangeCloseDate(
        DateOnly? closedThrough,
        string? note,
        DateOnly lastFinalDay,
        DateOnly? storedThrough,
        int changedByUserId,
        DateTimeOffset changedAt,
        UnsettledUnitPrice? unsettledPrice = null)
    {
        if (closedThrough == ClosedThrough)
        {
            throw new CloseDateChangeException(
                CloseDateChangeException.ClosedThroughField,
                closedThrough is { } same ? $"The period is already closed through {Format(same)}." : "No period is closed.");
        }

        if (closedThrough > lastFinalDay)
        {
            throw new CloseDateChangeException(
                CloseDateChangeException.ClosedThroughField,
                $"closedThrough cannot be later than {Format(lastFinalDay)} (UTC), the last final day.");
        }

        var kind = ClosedThrough is null || closedThrough > ClosedThrough ? CloseDateChangeKind.Close : CloseDateChangeKind.Reopen;

        // Fund-units R39: the price row of a closed pricing day is always stored before the close.
        if (kind == CloseDateChangeKind.Close && unsettledPrice is { } price && closedThrough >= price.Day)
        {
            throw new CloseDateChangeException(
                CloseDateChangeException.ClosedThroughField,
                $"The unit price of {price.FundName} is not settled for {Format(price.Day)} yet. The period can be closed through {Format(price.Day.AddDays(-1))}.");
        }

        // Closed-day valuations R15: a stored valuation of an External account relies on its day staying closed.
        if (kind == CloseDateChangeKind.Reopen && storedThrough is { } floor && (closedThrough is not { } to || to < floor))
        {
            throw new CloseDateChangeException(
                CloseDateChangeException.ClosedThroughField,
                $"The close date cannot move back before {Format(floor)} (UTC): valuations of External accounts are stored through that day.");
        }
        if (kind == CloseDateChangeKind.Reopen && string.IsNullOrWhiteSpace(note))
        {
            throw new CloseDateChangeException(
                CloseDateChangeException.NoteField, "A note is required to move the close date back.");
        }

        var trimmed = note?.Trim();
        if (trimmed is { Length: 0 or > 200 })
        {
            throw new CloseDateChangeException(CloseDateChangeException.NoteField, NoteLengthMessage);
        }

        var change = CloseDateChange.Record(Id, kind, ClosedThrough, closedThrough, trimmed, changedByUserId, changedAt);
        ClosedThrough = closedThrough;
        return change;
    }

    /// <summary>The custody modes new Accounts of this Tenant may be opened with, External before Custodial.</summary>
    public IReadOnlyList<CustodyMode> AllowedCustodyModes =>
        Enum.GetValues<CustodyMode>().Where(Allows).ToList();

    /// <summary>Replaces the allowed custody modes (tenant-custody-modes R2). An empty set is refused.</summary>
    public void SetAllowedCustodyModes(IReadOnlyCollection<CustodyMode> modes)
    {
        var external = modes?.Contains(CustodyMode.External) ?? false;
        var custodial = modes?.Contains(CustodyMode.Custodial) ?? false;
        if (!external && !custodial)
        {
            throw new DomainException("A tenant must allow at least one custody mode.");
        }

        AllowsExternalAccounts = external;
        AllowsCustodialAccounts = custodial;
    }

    public bool Allows(CustodyMode mode) => mode switch
    {
        CustodyMode.External => AllowsExternalAccounts,
        CustodyMode.Custodial => AllowsCustodialAccounts,
        _ => false
    };

    private static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static void EnsureReportingCurrency(Currency currency)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Reporting currency is required.");
        }

        if (!currency.IsActive)
        {
            throw new DomainException("Reporting currency must be enabled.");
        }
    }
}
