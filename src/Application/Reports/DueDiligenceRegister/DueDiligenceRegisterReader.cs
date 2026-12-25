using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// Due-diligence-file-and-register R36 to R42: the register of one Tenant, read in sets with no person's permission in
/// the way: a report has no caller. The state of a record, the review days and "screened" come from the functions the
/// reads of the earlier specs use (<see cref="ReviewReader.Dates"/>, <see cref="ScreeningReader.Of"/>); the keep-until day
/// and overdue from <see cref="RecordKeepingSettings"/>. It reads no document, no copy, no particular but the name and the
/// country of R38, no note and no reason; of the verifications, only the firm and the records of one by reliance
/// (due-diligence-reliance R31).
/// </summary>
public sealed class DueDiligenceRegisterReader(IApplicationDbContext db)
{
    private static readonly string[] StatusOrder =
    [
        DueDiligenceReader.NoneStatus,
        nameof(DueDiligenceSubmissionStatus.InPreparation),
        nameof(DueDiligenceSubmissionStatus.Submitted),
        nameof(DueDiligenceSubmissionStatus.Declined),
        nameof(DueDiligenceSubmissionStatus.Approved)
    ];

    public async Task<DueDiligenceRegisterRead> ReadAsync(
        int tenantId, DateOnly? to, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // R39: the year ends on to, or on the UTC day before the register is made.
        var last = to ?? today.AddDays(-1);
        var first = last.AddYears(-1).AddDays(1);

        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.RiskRatingRows)
            .SingleAsync(row => row.Id == tenantId, cancellationToken);
        var settings = tenant.RecordKeeping;
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == tenantId)
            .Select(user => new { user.Id, user.PublicId, user.Name, user.Role, user.Status, user.AdviserId, user.Created })
            .ToListAsync(cancellationToken);
        var names = people.ToDictionary(person => person.Id, person => person.Name);
        var customers = people.Where(person => person.Role == UserRole.Customer).ToList();

        var records = (await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTrackingWithIdentityResolution()
                .Include(record => record.Parties)
                .Include(record => record.Submissions).ThenInclude(submission => submission.Parties)
                .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
                .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
                .Include(record => record.Submissions).ThenInclude(submission => submission.RestsOn)
                .Where(record => record.TenantId == tenantId)
                .ToListAsync(cancellationToken))
            .ToDictionary(record => record.CustomerId);
        var recordIds = records.Values.Select(record => record.Id).ToList();
        var screenings = (await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
                .Where(screening => screening.TenantId == tenantId && recordIds.Contains(screening.RecordId))
                .ToListAsync(cancellationToken))
            .ToLookup(screening => screening.RecordId);
        var hits = (await db.ScreeningHits.IgnoreQueryFilters().AsNoTracking()
                .Where(hit => hit.TenantId == tenantId && recordIds.Contains(hit.RecordId))
                .ToListAsync(cancellationToken))
            .ToLookup(hit => hit.RecordId);
        var dueSince = await db.DueDiligenceReviewReasons.IgnoreQueryFilters().AsNoTracking()
            .Where(reason => reason.TenantId == tenantId && reason.Status == ReviewReasonStatus.Open)
            .GroupBy(reason => reason.RecordId)
            .Select(group => new { RecordId = group.Key, Since = group.Min(reason => reason.RaisedAt) })
            .ToDictionaryAsync(row => row.RecordId, row => row.Since, cancellationToken);
        var noUpdate = await db.NoUpdateDecisions.IgnoreQueryFilters().AsNoTracking()
            .Where(decision => decision.TenantId == tenantId)
            .GroupBy(decision => decision.RecordId)
            .Select(group => new { RecordId = group.Key, At = group.Max(decision => decision.DecidedAt) })
            .ToDictionaryAsync(row => row.RecordId, row => row.At, cancellationToken);
        var restricted = (await db.CustomerRestrictions.IgnoreQueryFilters().AsNoTracking()
                .Where(restriction => restriction.TenantId == tenantId && restriction.LiftedAt == null)
                .Select(restriction => restriction.CustomerId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var alerts = await db.MonitoringAlerts.IgnoreQueryFilters().AsNoTracking()
            .Where(alert => alert.TenantId == tenantId)
            .Select(alert => new { alert.CustomerId, alert.Status, alert.Outcome, alert.RaisedAt })
            .ToListAsync(cancellationToken);
        var openAlerts = alerts.Where(alert => alert.Status == MonitoringAlertStatus.Open)
            .GroupBy(alert => alert.CustomerId)
            .ToDictionary(group => group.Key, group => group.Count());
        var firstAccounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking().OfCustomers()
            .Where(account => account.TenantId == tenantId)
            .GroupBy(account => account.CustomerId)
            .Select(group => new { CustomerId = group.Key, First = group.Min(account => account.Created) })
            .ToDictionaryAsync(row => row.CustomerId!.Value, row => row.First, cancellationToken);
        var ends = await db.BusinessRelationshipEnds.IgnoreQueryFilters().AsNoTracking()
            .Where(end => end.TenantId == tenantId && end.WithdrawnAt == null)
            .ToDictionaryAsync(end => end.CustomerId, end => end.EndedOn, cancellationToken);

        // Due-diligence-reliance R31: the verifications by reliance in force of the Tenant, with the firm they kept.
        var byReliance = await db.IdentityVerifications.IgnoreQueryFilters().AsNoTracking()
            .Where(verification => verification.TenantId == tenantId
                                   && verification.Method == VerificationMethod.Reliance
                                   && verification.WithdrawnAt == null)
            .Select(verification => new
            {
                verification.Id,
                verification.RelianceFirmName,
                Awaited = verification.RecordsRequestedOn != null && verification.RecordsReceivedOn == null
            })
            .ToDictionaryAsync(row => row.Id, row => (Firm: row.RelianceFirmName!, row.Awaited), cancellationToken);

        var lines = new List<(RegisterLine Line, string Kind)>();
        foreach (var customer in customers)
        {
            records.TryGetValue(customer.Id, out var record);
            var line = new RegisterLine(
                customer.PublicId,
                customer.Name,
                customer.Status.ToString(),
                Day(customer.Created),
                customer.AdviserId is { } adviser ? names.GetValueOrDefault(adviser, string.Empty) : string.Empty,
                record?.HolderKind.ToString(),
                record is null ? null : LegalName(record),
                record?.Status.ToString() ?? DueDiligenceReader.NoneStatus,
                record?.ChangeStatus?.ToString(),
                record?.StatusAt,
                record is null ? null : Approved(record),
                record is null ? null : Review(tenant, record, dueSince, noUpdate, settings, today),
                Screening(record, screenings, hits),
                Marks(record, hits),
                restricted.Contains(customer.Id),
                openAlerts.GetValueOrDefault(customer.Id),
                firstAccounts.ContainsKey(customer.Id),
                firstAccounts.TryGetValue(customer.Id, out var account) ? Day(account) : null,
                ends.TryGetValue(customer.Id, out var endedOn) ? new RegisterRelationship(endedOn, settings.KeepUntil(endedOn)) : null,
                record is null ? null : Reliance(record, byReliance));
            lines.Add((line, record?.HolderKind is HolderKind.Company or HolderKind.Trust ? "Entity" : "Individual"));
        }

        var ordered = lines
            .OrderBy(row => row.Line.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Line.CustomerId)
            .ToList();
        var year = Year(ordered, first, last, alerts.Select(alert => (alert.RaisedAt, alert.Status, alert.Outcome)).ToList());
        return new DueDiligenceRegisterRead(
            tenant.Name,
            settings,
            first,
            last,
            now,
            ordered.Select(row => row.Line).ToList(),
            year,
            Now(ordered.Select(row => row.Line).ToList(), today));
    }

    private static DateOnly Day(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    /// <summary>R38: the approved submission while the record is approved, else the current one.</summary>
    private static DueDiligenceSubmission Reference(DueDiligenceRecord record) =>
        record.Status == DueDiligenceSubmissionStatus.Approved && record.ApprovedSubmission is { } approved
            ? approved
            : record.CurrentSubmission;

    private static string? LegalName(DueDiligenceRecord record)
    {
        var reference = Reference(record);
        var party = record.CustomerParty;
        if (party.Kind == PartyKind.Person)
        {
            var person = reference.ParticularsOf(party);
            var name = string.Join(' ', new[] { person.FirstName, person.MiddleNames, person.FamilyName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            return name.Length == 0 ? null : name;
        }

        return reference.EntityOf(party)?.LegalName;
    }

    private static RegisterApproved? Approved(DueDiligenceRecord record)
    {
        if (record.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return null;
        }

        var firstApproved = record.Submissions
            .Where(submission => submission.Status == DueDiligenceSubmissionStatus.Approved)
            .MinBy(submission => submission.Number)!;
        return new RegisterApproved(
            approved.Number,
            Day(approved.DecidedAt!.Value),
            (approved.Level ?? DueDiligenceLevel.Standard).ToString(),
            approved.RiskRatingName ?? string.Empty,
            approved.RiskRatingBand?.ToString() ?? string.Empty,
            Day(firstApproved.DecidedAt!.Value));
    }

    private static RegisterReview? Review(
        Tenant tenant,
        DueDiligenceRecord record,
        IReadOnlyDictionary<int, DateTimeOffset> dueSince,
        IReadOnlyDictionary<int, DateTimeOffset> noUpdate,
        RecordKeepingSettings settings,
        DateOnly today)
    {
        if (record.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return null;
        }

        var dates = ReviewReader.Dates(tenant, approved, noUpdate.TryGetValue(record.Id, out var at) ? at : null);
        if (!dueSince.TryGetValue(record.Id, out var since))
        {
            return new RegisterReview(Day(dates.LastReviewedAt), dates.NextReviewOn, false, null, false, null);
        }

        // R13: overdue after reviewOverdueDays of the Tenant, counted from the oldest open reason.
        return new RegisterReview(
            Day(dates.LastReviewedAt),
            dates.NextReviewOn,
            true,
            since,
            settings.IsOverdue(since, today),
            RecordKeepingSettings.DueDays(since, today));
    }

    private static RegisterScreening Screening(
        DueDiligenceRecord? record, ILookup<int, DueDiligenceScreening> screenings, ILookup<int, ScreeningHit> hits)
    {
        if (record is null)
        {
            return new RegisterScreening(false, 0);
        }

        var screening = ScreeningReader.Of(record, screenings[record.Id].ToList(), hits[record.Id].ToList());
        return new RegisterScreening(screening.Screened, screening.HitsToDecide);
    }

    /// <summary>R38: what a person of the firm decided or wrote, read from the reference submission.</summary>
    private static RegisterMarks Marks(DueDiligenceRecord? record, ILookup<int, ScreeningHit> hits)
    {
        if (record is null)
        {
            return new RegisterMarks(false, false, RegisterMarks.NotKnown, null);
        }

        var reference = Reference(record);
        var persons = record.PartiesIn(reference)
            .Where(party => party.Kind == PartyKind.Person)
            .Select(party => party.Id)
            .ToHashSet();
        var politicallyExposed = reference.CircumstancePoliticallyExposedPerson
                                 || hits[record.Id].Any(hit => persons.Contains(hit.PartyId)
                                                               && hit.Kind == ScreeningHitKind.PoliticallyExposedPerson
                                                               && hit.Status == ScreeningHitStatus.Match);
        var personalAssetVehicle = record.HolderKind == HolderKind.Trust || reference.CircumstancePersonalAssetVehicle;
        var country = reference.AddressOf(record.CustomerParty)?.Country;
        return country switch
        {
            null => new RegisterMarks(politicallyExposed, personalAssetVehicle, RegisterMarks.NotKnown, null),
            "NZ" => new RegisterMarks(politicallyExposed, personalAssetVehicle, RegisterMarks.NewZealand, null),
            _ => new RegisterMarks(politicallyExposed, personalAssetVehicle, RegisterMarks.Overseas, country)
        };
    }

    /// <summary>Due-diligence-reliance R31: the firms of the verifications by reliance in force that the approved
    /// submission of an approved record rests on, and whether one awaits its records; null for any other record.</summary>
    private static RegisterReliance? Reliance(
        DueDiligenceRecord record, IReadOnlyDictionary<int, (string Firm, bool Awaited)> byReliance)
    {
        if (record.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return null;
        }

        var restsOn = approved.RestsOn
            .Where(row => byReliance.ContainsKey(row.VerificationId))
            .Select(row => byReliance[row.VerificationId])
            .ToList();
        return restsOn.Count == 0
            ? null
            : new RegisterReliance(
                restsOn.Select(row => row.Firm).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList(),
                restsOn.Any(row => row.Awaited));
    }

    /// <summary>R39, R40: the counts of the year from <paramref name="first"/> to <paramref name="last"/>.</summary>
    private static RegisterYearCounts Year(
        IReadOnlyList<(RegisterLine Line, string Kind)> lines,
        DateOnly first,
        DateOnly last,
        IReadOnlyList<(DateTimeOffset RaisedAt, MonitoringAlertStatus Status, AlertOutcome? Outcome)> alerts)
    {
        var inYear = lines
            .Where(row => row.Line.CreatedOn <= last && !(row.Line.Relationship is { } end && end.EndedOn < first))
            .ToList();
        var atEnd = inYear.Where(row => !(row.Line.Relationship is { } end && end.EndedOn <= last)).ToList();
        var approved = inYear.Count(row => row.Line.Approved is { } approval && approval.FirstOn <= last);
        var account = inYear.Count(row =>
            !(row.Line.Approved is { } approval && approval.FirstOn <= last) && row.Line.FirstAccountOn is { } on && on <= last);
        var countries = inYear
            .Where(row => row.Line.Marks.Residence == RegisterMarks.Overseas)
            .GroupBy(row => row.Line.Marks.Country!)
            .Select(group => (Country: group.Key, Count: group.Count()))
            .OrderByDescending(row => row.Count).ThenBy(row => row.Country, StringComparer.Ordinal)
            .Take(5)
            .ToList();
        string KindOf((RegisterLine Line, string Kind) row) => row.Line.Marks.Residence switch
        {
            RegisterMarks.NewZealand => row.Kind == "Entity" ? RegisterYearCounts.EntityNewZealand : RegisterYearCounts.IndividualNewZealand,
            RegisterMarks.Overseas => row.Kind == "Entity" ? RegisterYearCounts.EntityOverseas : RegisterYearCounts.IndividualOverseas,
            _ => RegisterYearCounts.NotKnown
        };
        var kinds = Shares(
            [
                RegisterYearCounts.IndividualNewZealand, RegisterYearCounts.IndividualOverseas, RegisterYearCounts.EntityNewZealand,
                RegisterYearCounts.EntityOverseas, RegisterYearCounts.NotKnown
            ],
            atEnd.Select(KindOf).ToList());
        var raised = alerts.Where(alert => Day(alert.RaisedAt) >= first && Day(alert.RaisedAt) <= last).ToList();
        return new RegisterYearCounts(
            inYear.Count,
            approved,
            account,
            inYear.Count - approved - account,
            inYear.Count(row => row.Line.Marks.PoliticallyExposed),
            inYear.Count(row => row.Line.Marks.PersonalAssetVehicle),
            inYear.Count(row => row.Line.Marks.Residence == RegisterMarks.Overseas),
            countries,
            atEnd.Count,
            kinds,
            lines.Count(row => row.Line.CreatedOn >= first && row.Line.CreatedOn <= last),
            lines.Count(row => row.Line.Relationship is { } end && end.EndedOn >= first && end.EndedOn <= last),
            raised.Count,
            raised.Count(alert => alert.Status == MonitoringAlertStatus.Closed && alert.Outcome == AlertOutcome.Explained),
            raised.Count(alert => alert.Status == MonitoringAlertStatus.Closed && alert.Outcome == AlertOutcome.Unexplained),
            raised.Count(alert => alert.Status == MonitoringAlertStatus.Open));
    }

    /// <summary>R40: each kind's count and its share in percent to one decimal place; the shares are rounded by the
    /// largest remainder, so that they add up to 100.0 when there is anyone to count.</summary>
    private static IReadOnlyList<RegisterShare> Shares(IReadOnlyList<string> order, IReadOnlyList<string> kinds)
    {
        var total = kinds.Count;
        var counts = order.Select(kind => kinds.Count(value => value == kind)).ToList();
        if (total == 0)
        {
            return order.Select(kind => new RegisterShare(kind, 0, 0m)).ToList();
        }

        // Tenths of a percent: floor each, then give the rest to the largest remainders, the first kind first.
        var exact = counts.Select(count => count * 1000m / total).ToList();
        var tenths = exact.Select(Math.Floor).ToList();
        var rest = 1000 - (int)tenths.Sum();
        foreach (var index in Enumerable.Range(0, order.Count)
                     .OrderByDescending(index => exact[index] - tenths[index]).ThenBy(index => index).Take(rest))
        {
            tenths[index] += 1;
        }

        return order.Select((kind, index) => new RegisterShare(kind, counts[index], tenths[index] / 10m)).ToList();
    }

    /// <summary>R41: the counts of now, over every line.</summary>
    private static RegisterNowCounts Now(IReadOnlyList<RegisterLine> lines, DateOnly today)
    {
        var approved = lines.Where(line => line.Approved is not null).ToList();
        var cells = new List<(string Level, string Band, int Count)>();
        foreach (var level in new[] { nameof(DueDiligenceLevel.Standard), nameof(DueDiligenceLevel.Enhanced) })
        {
            foreach (var band in new[] { nameof(RiskBand.Low), nameof(RiskBand.Medium), nameof(RiskBand.High) })
            {
                cells.Add((level, band, approved.Count(line => line.Approved!.Level == level && line.Approved.RiskRatingBand == band)));
            }
        }

        return new RegisterNowCounts(
            lines.Count,
            StatusOrder.Select(status => (status, lines.Count(line => line.RecordStatus == status))).ToList(),
            lines.Count(line => line.Change is not null),
            cells,
            lines.Count(line => line.Review is { Due: true }),
            lines.Count(line => line.Review is { Overdue: true }),
            approved.Count(line => line.Review is { NextReviewOn: null }),
            lines.Count(line => line.Restricted),
            lines.Count(line => line.Screening.HitsToDecide > 0),
            lines.Count(line => line.OpenAlerts > 0),
            lines.Count(line => line.Relationship is not null),
            lines.Count(line => line.Relationship is { } end && end.KeepUntil < today),
            lines.Count(line => line.Reliance is not null),
            lines.Count(line => line.Reliance is { RecordsAwaited: true }));
    }
}
