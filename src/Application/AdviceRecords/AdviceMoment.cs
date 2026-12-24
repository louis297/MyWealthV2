using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Disclosure;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Portfolios.Queries.GetPortfolioById;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>
/// Advice-records R24, R26, R38: what records of one Tenant rest on at this moment. The read of a record in preparation, the
/// lists and the give all take it from here, so that the read never says "nothing missing" of a record the give refuses.
/// </summary>
internal sealed class AdviceMoment
{
    private readonly IApplicationDbContext _db;
    private readonly int _tenantId;
    private readonly Dictionary<int, FactFind> _factFinds;
    private readonly Dictionary<int, RiskProfileAssessment> _assessments;
    private readonly Dictionary<int, AdviceAccount> _accounts;
    private readonly Dictionary<int, Portfolio> _portfolios;
    private readonly IReadOnlyList<string> _riskProfiles;
    private readonly HashSet<int> _replacedThatStand;
    private readonly DisclosureMoment _disclosures;

    private AdviceMoment(
        IApplicationDbContext db,
        int tenantId,
        Dictionary<int, FactFind> factFinds,
        Dictionary<int, RiskProfileAssessment> assessments,
        Dictionary<int, AdviceAccount> accounts,
        Dictionary<int, Portfolio> portfolios,
        IReadOnlyList<string> riskProfiles,
        HashSet<int> replacedThatStand,
        DisclosureMoment disclosures,
        DisclosureSettings disclosureSettings)
    {
        _db = db;
        _tenantId = tenantId;
        _factFinds = factFinds;
        _assessments = assessments;
        _accounts = accounts;
        _portfolios = portfolios;
        _riskProfiles = riskProfiles;
        _replacedThatStand = replacedThatStand;
        _disclosures = disclosures;
        DisclosureSettings = disclosureSettings;
    }

    /// <summary>With <paramref name="adviserId"/>, that a give names, the disclosure is looked at for that Adviser and not for the
    /// one of the Customer now (advice-disclosure R26).</summary>
    public static async Task<AdviceMoment> ReadAsync(
        IApplicationDbContext db,
        int tenantId,
        IReadOnlyCollection<AdviceRecord> records,
        CancellationToken cancellationToken,
        int? adviserId = null)
    {
        var customerIds = records.Select(record => record.CustomerId).Distinct().ToList();
        var recommendations = records.SelectMany(record => record.Recommendations).ToList();

        var factFinds = await db.FactFinds.AsNoTracking()
            .Include(row => row.Versions).ThenInclude(version => version.Goals).ThenInclude(statement => statement.Goal)
            .Where(row => row.TenantId == tenantId && customerIds.Contains(row.CustomerId))
            .ToDictionaryAsync(row => row.CustomerId, cancellationToken);

        // Risk-profiles R27: the current assessment is the one in force with the latest stated day, then the last recorded.
        var assessments = (await db.RiskProfileAssessments.AsNoTracking()
                .Include(row => row.Profile)
                .Where(row => row.TenantId == tenantId && customerIds.Contains(row.CustomerId) && row.WithdrawnAt == null)
                .ToListAsync(cancellationToken))
            .GroupBy(row => row.CustomerId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(row => row.StatedOn)
                    .ThenByDescending(row => row.RecordedAt).ThenByDescending(row => row.Id).First());

        var accountIds = recommendations.Select(row => row.AccountId).OfType<int>().Distinct().ToList();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(row => row.TenantId == tenantId && accountIds.Contains(row.Id))
            .Select(row => new
            {
                row.Id,
                IsOpenCustodial = row.Status == AccountStatus.Open && row.CustodyMode == CustodyMode.Custodial,
                HeldPortfolioId = db.AccountPortfolioAssignments
                    .Where(assignment => assignment.AccountId == row.Id && assignment.Status == AssignmentStatus.Active)
                    .Select(assignment => (int?)assignment.PortfolioId)
                    .SingleOrDefault()
            })
            .ToDictionaryAsync(row => row.Id, row => new AdviceAccount(row.IsOpenCustodial, row.HeldPortfolioId), cancellationToken);

        var portfolioIds = recommendations.Select(row => row.PortfolioId)
            .Concat(accounts.Values.Select(account => account.HeldPortfolioId))
            .OfType<int>().Distinct().ToList();
        var portfolios = await db.Portfolios
            .Include(portfolio => portfolio.Lines)
            .Where(portfolio => portfolio.TenantId == tenantId && portfolioIds.Contains(portfolio.Id))
            .ToDictionaryAsync(portfolio => portfolio.Id, cancellationToken);
        await GetPortfolioByIdQueryHandler.LoadSuitedProfilesAsync(db, portfolioIds, cancellationToken);

        // R16, R25: a replaced record stands while it is given and no other given record names it.
        var replacedIds = records.Select(record => record.ReplacesAdviceRecordId).OfType<int>().Distinct().ToList();
        var stand = replacedIds.Count == 0
            ? []
            : await db.AdviceRecords.AsNoTracking()
                .Where(row => row.TenantId == tenantId && replacedIds.Contains(row.Id) && row.Status == AdviceRecordStatus.Given
                              && !db.AdviceRecords.Any(later =>
                                  later.ReplacesAdviceRecordId == row.Id && later.Status == AdviceRecordStatus.Given))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);

        return new AdviceMoment(
            db, tenantId, factFinds, assessments, accounts, portfolios,
            await CurrentRiskProfiles.NamesAsync(db, tenantId, cancellationToken), [.. stand],
            await DisclosureMoment.ReadAsync(db, tenantId, customerIds, cancellationToken, adviserId),
            new DisclosureSettings(await db.Tenants.AsNoTracking()
                .Where(tenant => tenant.Id == tenantId)
                .Select(tenant => tenant.AdviceNeedsDisclosure)
                .SingleAsync(cancellationToken)));
    }

    /// <summary>Advice-disclosure R30: the setting of the Tenant.</summary>
    public DisclosureSettings DisclosureSettings { get; }

    /// <summary>The fact find of the Customer of <paramref name="record"/>, or null.</summary>
    public FactFind? FactFindOf(AdviceRecord record) => _factFinds.GetValueOrDefault(record.CustomerId);

    /// <summary>The current assessment of the Customer of <paramref name="record"/>, or null.</summary>
    public RiskProfileAssessment? AssessmentOf(AdviceRecord record) => _assessments.GetValueOrDefault(record.CustomerId);

    /// <summary>Advice-disclosure R27, R29: the disclosure of the Customer of <paramref name="record"/> at this moment, or as of
    /// <paramref name="day"/>.</summary>
    public DisclosureState DisclosureOf(AdviceRecord record, DateOnly? day = null) => _disclosures.StateOf(record.CustomerId, day);

    /// <summary>The basis for a read, and with <paramref name="projections"/> for the checks of a give (goal-projections
    /// R30).</summary>
    public AdviceBasis BasisOf(AdviceRecord record, IReadOnlyDictionary<int, AdviceProjectionBasis>? projections = null) =>
        BasisOf(record, null, null, null, projections);

    /// <summary>R27: the basis with what only a give keeps: the net worth and each portfolio as its read gives it, as JSON, and
    /// the state of the disclosure on the day of the advice (advice-disclosure R34).</summary>
    public async Task<AdviceBasis> KeptBasisAsync(
        AdviceRecord record,
        DateOnly givenOn,
        FactFindNetWorthDto netWorth,
        IReadOnlyDictionary<int, AdviceProjectionBasis> projections,
        CancellationToken cancellationToken) =>
        BasisOf(record, givenOn, AdviceSnapshots.Write(netWorth), await PortfolioItemsAsync(cancellationToken), projections);

    private AdviceBasis BasisOf(
        AdviceRecord record,
        DateOnly? givenOn,
        string? netWorthJson,
        IReadOnlyDictionary<int, AdvicePortfolioDto>? items,
        IReadOnlyDictionary<int, AdviceProjectionBasis>? projections)
    {
        var version = FactFindOf(record)?.WorkingVersion;
        var assessment = AssessmentOf(record);
        return new AdviceBasis
        {
            FactFindVersionId = version?.Id,
            Goals = version?.Goals.Select(statement => statement.GoalId).ToHashSet() ?? [],
            Profile = assessment is null
                ? null
                : new AdviceProfile(assessment.Id, assessment.Profile.Name, assessment.Profile.Description),
            Accounts = _accounts,
            Portfolios = _portfolios.ToDictionary(
                entry => entry.Key,
                entry => new AdvicePortfolio(
                    entry.Value.Name,
                    entry.Value.IsActive,
                    assessment is null
                        ? SuitedProfileMatch.NotStated
                        : entry.Value.MatchFor(assessment.Profile.Name, _riskProfiles),
                    items is null ? null : AdviceSnapshots.Write(items[entry.Key]))),
            NetWorthJson = netWorthJson,
            ReplacedStands = record.ReplacesAdviceRecordId is not { } replaced || _replacedThatStand.Contains(replaced),
            AdviceNeedsDisclosure = DisclosureSettings.AdviceNeedsDisclosure,
            Disclosure = DisclosureOf(record).NatureAndScope,
            DisclosureOnTheDay = givenOn is { } day ? DisclosureOf(record, day).NatureAndScope : null,
            Projections = projections ?? new Dictionary<int, AdviceProjectionBasis>()
        };
    }

    /// <summary>R27: each portfolio by its internal id as its read gives it.</summary>
    public async Task<IReadOnlyDictionary<int, AdvicePortfolioDto>> PortfolioItemsAsync(CancellationToken cancellationToken)
    {
        if (_portfolios.Count == 0)
        {
            return new Dictionary<int, AdvicePortfolioDto>();
        }

        var tenant = await _db.Tenants.AsNoTracking().SingleAsync(row => row.Id == _tenantId, cancellationToken);
        var instruments = await GetPortfolioByIdQueryHandler.LineInstrumentsAsync(
            _db, _portfolios.Values.SelectMany(portfolio => portfolio.Lines).Select(line => line.InstrumentId), cancellationToken);
        var authors = await GetPortfolioByIdQueryHandler.PurposeAuthorsAsync(_db, _portfolios.Values, cancellationToken);
        return _portfolios.ToDictionary(
            entry => entry.Key,
            entry => AdvicePortfolioDto.From(PortfolioDto.From(entry.Value, tenant, instruments, _riskProfiles, authors)));
    }
}
