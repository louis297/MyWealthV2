using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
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

    /// <summary>R1: the record of <paramref name="customer"/> with its recommendations, tracked; else 404.</summary>
    public static async Task<AdviceRecord> StoredAsync(
        IApplicationDbContext db, User customer, Guid adviceRecordId, CancellationToken cancellationToken) =>
        await Of(db, customer)
            .Include(row => row.Recommendations).ThenInclude(row => row.Goals)
            .SingleOrDefaultAsync(row => row.PublicId == adviceRecordId, cancellationToken)
        ?? throw new NotFoundException("Advice record", adviceRecordId);

    /// <summary>The staff item of <paramref name="record"/>, with what it rests on as it is now.</summary>
    public static async Task<AdviceRecordDto> ItemAsync(
        IApplicationDbContext db, AdviceRecord record, CancellationToken cancellationToken)
    {
        var moment = await AdviceMoment.ReadAsync(db, record.TenantId, [record], cancellationToken);
        var factFind = moment.FactFindOf(record);
        var assessment = moment.AssessmentOf(record);
        var basis = moment.BasisOf(record);
        var portfolios = await moment.PortfolioItemsAsync(cancellationToken);
        var accounts = await AccountsAsync(db, record, cancellationToken);
        var goals = await GoalsAsync(db, record, factFind, cancellationToken);
        var updatedBy = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => user.Id == record.UpdatedByUserId)
            .Select(user => new PersonRefDto(user.PublicId, user.Name))
            .SingleOrDefaultAsync(cancellationToken);

        return new AdviceRecordDto(
            record.PublicId,
            record.Status.ToString(),
            record.Title,
            record is { ScopeText: null, ScopeLimits: null, ScopeExplainedOn: null }
                ? null
                : new AdviceScopeDto(record.ScopeText, record.ScopeLimits, record.ScopeExplainedOn),
            await ReplacesAsync(db, record, cancellationToken),
            null,
            record.ChangeFromEarlier,
            factFind is null
                ? null
                : new AdviceFactFindDto(
                    factFind.WorkingVersion.Number, factFind.Missing().Select(part => part.ToString()).ToList()),
            assessment is null
                ? null
                : new AdviceRiskProfileDto(
                    assessment.PublicId, assessment.StatedOn, assessment.Profile.Name, assessment.Profile.Description,
                    assessment.IsWithdrawn),
            null,
            record.RecommendationsInOrder().Select(Recommendation).ToList(),
            record.OtherAdvice,
            record is { Conflicts: null, ExtraCare: null } ? null : new AdviceConductDto(record.Conflicts, record.ExtraCare),
            Names(record.Needs(basis)),
            null,
            null,
            [],
            null,
            updatedBy,
            record.UpdatedAt,
            Convert.ToBase64String(record.RowVersion));

        AdviceRecommendationDto Recommendation(AdviceRecommendation row) => new(
            row.PublicId,
            row.AccountId is { } account ? accounts[account] : null,
            row.Action.ToString(),
            row.PortfolioIn(basis) is { } portfolio ? portfolios[portfolio] : null,
            row.HeldPortfolioIn(basis) is { } held ? new AdviceHeldPortfolioDto(portfolios[held].Id, portfolios[held].Name) : null,
            row.Goals.Select(goal => goals[goal.GoalId]).OrderBy(goal => goal.Name, StringComparer.Ordinal).ToList(),
            row.Reasons,
            row.Benefits,
            row.Risks,
            row.Alternatives,
            row.WhatChanges,
            row.DepartureReason,
            row.MatchIn(basis)?.ToString(),
            Names(row.Needs(basis)));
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

    /// <summary>R38: the goals the recommendations name, by internal id. A goal that the working version dropped has the name of
    /// the latest version that names it, or none.</summary>
    private static async Task<Dictionary<int, AdviceGoalDto>> GoalsAsync(
        IApplicationDbContext db, AdviceRecord record, FactFind? factFind, CancellationToken cancellationToken)
    {
        var ids = record.Recommendations.SelectMany(row => row.Goals).Select(goal => goal.GoalId).Distinct().ToList();
        if (ids.Count == 0 || factFind is null)
        {
            return [];
        }

        var names = factFind.Versions.OrderBy(version => version.Number)
            .SelectMany(version => version.Goals)
            .GroupBy(statement => statement.GoalId)
            .ToDictionary(group => group.Key, group => group.Last().Name);
        return (await db.FactFinds.AsNoTracking()
                .Where(row => row.Id == factFind.Id)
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
            .Select(row => new AdviceRecordRefDto(row.PublicId, row.Title, null))
            .SingleOrDefaultAsync(cancellationToken);
}
