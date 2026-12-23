using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R37, R38: the advice records of a Customer and the item of one.</summary>
internal static class AdviceRecordReader
{
    /// <summary>The records of one Customer of one Tenant.</summary>
    public static IQueryable<AdviceRecord> Of(IApplicationDbContext db, User customer) =>
        db.AdviceRecords.Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId);

    /// <summary>R1: the record of <paramref name="customer"/> with its recommendations, its projections and its decisions,
    /// tracked; else 404. Each is a query of its own: one query would return every recommendation once per decision.</summary>
    public static async Task<AdviceRecord> StoredAsync(
        IApplicationDbContext db, User customer, Guid adviceRecordId, CancellationToken cancellationToken)
    {
        var rows = Of(db, customer).Where(row => row.PublicId == adviceRecordId);
        var record = await rows
                         .Include(row => row.Recommendations).ThenInclude(row => row.Goals)
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException("Advice record", adviceRecordId);
        await rows.Include(row => row.Projections).ThenInclude(row => row.Accounts)
            .Include(row => row.Projections).ThenInclude(row => row.AssumptionsVersion)
            .LoadAsync(cancellationToken);
        if (record.Status != AdviceRecordStatus.InPreparation)
        {
            await rows.Include(row => row.Decisions).LoadAsync(cancellationToken);
        }

        return record;
    }

    /// <summary>R38: the staff item of <paramref name="record"/>, with what it rests on as it is now while it is in preparation,
    /// and as it was kept once it is given.</summary>
    public static async Task<AdviceRecordDto> ItemAsync(
        IApplicationDbContext db, GoalProjectionReader projections, AdviceRecord record, CancellationToken cancellationToken) =>
        record.Status == AdviceRecordStatus.InPreparation
            ? await ItemAsync(db, record, await NowAsync(db, projections, record, cancellationToken), cancellationToken)
            : await KeptItemAsync(db, record, cancellationToken);

    /// <summary>The same for a record that was given: nothing of it is worked out.</summary>
    public static async Task<AdviceRecordDto> KeptItemAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken) =>
        await ItemAsync(db, record, await KeptAsync(db, record, cancellationToken), cancellationToken);

    private static async Task<AdviceRecordDto> ItemAsync(
        IApplicationDbContext db, AdviceRecord record, Rests rests, CancellationToken cancellationToken)
    {
        var accounts = await AccountsAsync(db, record, cancellationToken);
        var people = await PeopleAsync(db, record, cancellationToken);
        var decisions = record.DecisionsLatestFirst().Select(Decision).ToList();
        var document = record.Status == AdviceRecordStatus.InPreparation
            ? null
            : await AdviceDocuments.OfRecordAsync(db, record.TenantId, record.PublicId, cancellationToken);

        return new AdviceRecordDto(
            record.PublicId,
            record.Status.ToString(),
            record.Title,
            record is { ScopeText: null, ScopeLimits: null, ScopeExplainedOn: null }
                ? null
                : new AdviceScopeDto(record.ScopeText, record.ScopeLimits, record.ScopeExplainedOn),
            await ReplacesAsync(db, record, cancellationToken),
            await ReplacedByAsync(db, record, cancellationToken),
            record.ChangeFromEarlier,
            rests.FactFind,
            rests.RiskProfile,
            rests.NetWorth,
            record.RecommendationsInOrder().Select(Recommendation).ToList(),
            rests.Projections,
            record.OtherAdvice,
            record is { Conflicts: null, ExtraCare: null } ? null : new AdviceConductDto(record.Conflicts, record.ExtraCare),
            rests.Disclosure is { } disclosure ? new AdviceRecordDisclosureDto(disclosure.ToString()) : null,
            rests.Missing,
            Given(record, people),
            decisions.FirstOrDefault(),
            decisions,
            record is { WithdrawnByUserId: { } by, WithdrawnByName: { } byName, WithdrawnAt: { } at, WithdrawalNote: { } note }
                ? new AdviceWithdrawalDto(new PersonRefDto(people[by].Id, byName), at, note)
                : null,
            document?.ToDto(),
            people.GetValueOrDefault(record.UpdatedByUserId),
            record.UpdatedAt,
            Convert.ToBase64String(record.RowVersion));

        AdviceDecisionDto Decision(AdviceDecision line) => new(
            line.Outcome.ToString(),
            line.DecidedOn,
            line.Channel.ToString(),
            line.Understanding,
            line.Note,
            new PersonRefDto(people[line.RecordedByUserId].Id, line.RecordedByName),
            line.RecordedAt);

        AdviceRecommendationDto Recommendation(AdviceRecommendation row)
        {
            var (portfolio, held, match, missing) = rests.Of(row);
            return new AdviceRecommendationDto(
                row.PublicId,
                row.AccountId is { } account ? accounts[account] : null,
                row.Action.ToString(),
                portfolio,
                held,
                row.Goals.Select(goal => rests.Goals[goal.GoalId]).OrderBy(goal => goal.Name, StringComparer.Ordinal).ToList(),
                row.Reasons,
                row.Benefits,
                row.Risks,
                row.Alternatives,
                row.WhatChanges,
                row.DepartureReason,
                match?.ToString(),
                missing);
        }
    }

    /// <summary>What a record rests on, of the moment or as it was kept.</summary>
    private sealed record Rests(
        AdviceFactFindDto? FactFind,
        AdviceRiskProfileDto? RiskProfile,
        FactFindNetWorthDto? NetWorth,
        StageState? Disclosure,
        IReadOnlyList<string> Missing,
        IReadOnlyDictionary<int, AdviceGoalDto> Goals,
        IReadOnlyList<GoalProjectionDto> Projections,
        Func<AdviceRecommendation, RecommendationRests> Of);

    private sealed record RecommendationRests(
        AdvicePortfolioDto? Portfolio, AdviceHeldPortfolioDto? Held, ProfileMatch? Match, IReadOnlyList<string> Missing);

    /// <summary>R24: a record in preparation, as things are now.</summary>
    private static async Task<Rests> NowAsync(
        IApplicationDbContext db, GoalProjectionReader projections, AdviceRecord record, CancellationToken cancellationToken)
    {
        var moment = await AdviceMoment.ReadAsync(db, record.TenantId, [record], cancellationToken);
        var factFind = moment.FactFindOf(record);
        var assessment = moment.AssessmentOf(record);
        var basis = moment.BasisOf(record);
        var portfolios = await moment.PortfolioItemsAsync(cancellationToken);
        return new Rests(
            FactFind(factFind?.WorkingVersion),
            assessment is null
                ? null
                : new AdviceRiskProfileDto(
                    assessment.PublicId, assessment.StatedOn, assessment.Profile.Name, assessment.Profile.Description,
                    assessment.IsWithdrawn),
            null,
            basis.Disclosure,
            Names(record.Needs(basis)),
            await GoalsAsync(db, record, factFind?.Versions ?? [], cancellationToken),
            await projections.NowAsync(record, cancellationToken),
            row => new RecommendationRests(
                row.PortfolioIn(basis) is { } portfolio ? portfolios[portfolio] : null,
                row.HeldPortfolioIn(basis) is { } held ? new AdviceHeldPortfolioDto(portfolios[held].Id, portfolios[held].Name) : null,
                row.MatchIn(basis),
                Names(row.Needs(basis))));
    }

    /// <summary>R27, R29: a given record, as it was at the give. Only that the assessment was withdrawn since is of now.</summary>
    private static async Task<Rests> KeptAsync(IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken)
    {
        var version = record.FactFindVersionId is { } versionId
            ? await db.FactFinds.AsNoTracking()
                .Where(row => row.CustomerId == record.CustomerId && row.TenantId == record.TenantId)
                .SelectMany(row => row.Versions)
                .Include(row => row.Goals).ThenInclude(statement => statement.Goal)
                .SingleAsync(row => row.Id == versionId, cancellationToken)
            : null;
        var assessment = record.AssessmentId is { } assessmentId
            ? await db.RiskProfileAssessments.AsNoTracking()
                .Where(row => row.Id == assessmentId)
                .Select(row => new { row.PublicId, row.StatedOn, Withdrawn = row.WithdrawnAt != null })
                .SingleAsync(cancellationToken)
            : null;
        var heldIds = record.Recommendations.Select(row => row.HeldPortfolioId).OfType<int>().ToList();
        var held = await db.Portfolios.AsNoTracking()
            .Where(row => row.TenantId == record.TenantId && heldIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        return new Rests(
            FactFind(version),
            assessment is null
                ? null
                : new AdviceRiskProfileDto(
                    assessment.PublicId, assessment.StatedOn, record.ProfileName!, record.ProfileDescription, assessment.Withdrawn),
            AdviceSnapshots.Read<FactFindNetWorthDto>(record.NetWorthJson!),
            record.DisclosureState,
            [],
            await GoalsAsync(db, record, version is null ? [] : [version], cancellationToken),
            await KeptProjectionsAsync(db, record, version, cancellationToken),
            row => new RecommendationRests(
                row.PortfolioJson is { } json ? AdviceSnapshots.Read<AdvicePortfolioDto>(json) : null,
                row.HeldPortfolioId is { } id ? new AdviceHeldPortfolioDto(held[id], row.HeldPortfolioName!) : null,
                row.ProfileMatch,
                []));
    }

    /// <summary>Goal-projections R31, R32: the projections as the give kept them. It took none of a goal that
    /// <paramref name="version"/> does not name (R30).</summary>
    private static async Task<IReadOnlyList<GoalProjectionDto>> KeptProjectionsAsync(
        IApplicationDbContext db, AdviceRecord record, FactFindVersion? version, CancellationToken cancellationToken)
    {
        if (record.Projections.Count == 0)
        {
            return [];
        }

        var ids = record.Projections.SelectMany(row => row.Accounts).Select(account => account.AccountId).ToList();
        var accounts = (await db.Accounts.AsNoTracking()
                .Where(row => row.TenantId == record.TenantId && ids.Contains(row.Id))
                .Select(row => new { row.Id, row.PublicId, row.Name })
                .ToListAsync(cancellationToken))
            .ToDictionary(row => row.Id, row => (row.PublicId, row.Name));
        return record.ProjectionsInOrder()
            .Select(row => GoalProjectionDto.Kept(row, version!.Goals.Single(goal => goal.GoalId == row.GoalId), accounts))
            .ToList();
    }

    private static AdviceFactFindDto? FactFind(FactFindVersion? version) => version is null
        ? null
        : new AdviceFactFindDto(version.Number, version.Missing().Select(part => part.ToString()).ToList());

    /// <summary>R27: the names are those of the give, the ids those of the people.</summary>
    private static AdviceGivenDto? Given(AdviceRecord record, IReadOnlyDictionary<int, PersonRefDto> people) =>
        record is
        {
            GivenOn: { } on, GivenChannel: { } channel, GivenAt: { } at,
            GivenByUserId: { } by, GivenByName: { } byName, AdviserUserId: { } adviser, AdviserName: { } adviserName
        }
            ? new AdviceGivenDto(
                on, channel.ToString(), at, new PersonRefDto(people[by].Id, byName), new PersonRefDto(people[adviser].Id, adviserName))
            : null;

    private static async Task<Dictionary<int, PersonRefDto>> PeopleAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken)
    {
        int?[] ids =
        [
            record.UpdatedByUserId, record.GivenByUserId, record.AdviserUserId, record.WithdrawnByUserId,
            .. record.Decisions.Select(line => (int?)line.RecordedByUserId)
        ];
        return await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
    }

    private static List<string> Names(IEnumerable<AdviceNeed> needs) => needs.Select(need => need.Gap.ToString()).ToList();

    /// <summary>R38: the name and the currency of an account are those of the moment, also on a given record.</summary>
    private static async Task<Dictionary<int, AdviceAccountDto>> AccountsAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken)
    {
        var ids = record.Recommendations.Select(row => row.AccountId).OfType<int>().ToList();
        return ids.Count == 0
            ? []
            : await db.Accounts.AsNoTracking()
                .Where(row => row.TenantId == record.TenantId && ids.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => new AdviceAccountDto(row.PublicId, row.Name, row.Currency), cancellationToken);
    }

    /// <summary>R38: the goals the recommendations name, by internal id, each with the name of the latest of
    /// <paramref name="versions"/> that names it, or none.</summary>
    private static async Task<Dictionary<int, AdviceGoalDto>> GoalsAsync(
        IApplicationDbContext db, AdviceRecord record, IReadOnlyList<FactFindVersion> versions, CancellationToken cancellationToken)
    {
        var ids = record.Recommendations.SelectMany(row => row.Goals).Select(goal => goal.GoalId).Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var names = versions.OrderBy(version => version.Number)
            .SelectMany(version => version.Goals)
            .GroupBy(statement => statement.GoalId)
            .ToDictionary(group => group.Key, group => group.Last().Name);
        return (await db.FactFinds.AsNoTracking()
                .Where(row => row.CustomerId == record.CustomerId && row.TenantId == record.TenantId)
                .SelectMany(row => row.Goals)
                .Where(goal => ids.Contains(goal.Id))
                .Select(goal => new { goal.Id, goal.PublicId })
                .ToListAsync(cancellationToken))
            .ToDictionary(goal => goal.Id, goal => new AdviceGoalDto(goal.PublicId, names.GetValueOrDefault(goal.Id)));
    }

    private static Task<AdviceRecordRefDto?> ReplacesAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken) =>
        db.AdviceRecords.AsNoTracking()
            .Where(row => row.Id == record.ReplacesAdviceRecordId)
            .Select(row => new AdviceRecordRefDto(row.PublicId, row.Title, row.GivenOn))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>R34: the given record that names this one, while this one is given. Nothing stores it, so a withdrawal of the
    /// later one puts this one in force again.</summary>
    private static async Task<AdviceRecordRefDto?> ReplacedByAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken) =>
        record.Status != AdviceRecordStatus.Given
            ? null
            : await db.AdviceRecords.AsNoTracking()
                .Where(row => row.ReplacesAdviceRecordId == record.Id && row.Status == AdviceRecordStatus.Given)
                .Select(row => new AdviceRecordRefDto(row.PublicId, row.Title, row.GivenOn))
                .SingleOrDefaultAsync(cancellationToken);
}
