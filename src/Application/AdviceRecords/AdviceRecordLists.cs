using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: what both staff lists take. Each filter is one name, or null for all.</summary>
public interface IAdviceRecordListQuery
{
    string? Status { get; }

    /// <summary>An outcome, or <c>None</c> for the records with no decision.</summary>
    string? Decision { get; }

    string? ProfileMatch { get; }

    int Page { get; }

    int PageSize { get; }
}

public abstract class AdviceRecordListQueryValidator<T> : AbstractValidator<T>
    where T : IAdviceRecordListQuery
{
    protected AdviceRecordListQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => status is null || AdviceRecordDocuments.Name<AdviceRecordStatus>(status) is not null)
            .WithMessage("Status must be InPreparation, Given or Withdrawn.");
        RuleFor(query => query.Decision)
            .Must(decision => decision is null or AdviceRecordLists.NoDecision
                              || AdviceRecordDocuments.Name<AdviceOutcome>(decision) is not null)
            .WithMessage("Decision must be Accepted, Declined, AcceptedInPart or None.");
        RuleFor(query => query.ProfileMatch)
            .Must(match => match is null || AdviceRecordDocuments.Name<ProfileMatch>(match) is not null)
            .WithMessage("ProfileMatch must be Named, NotNamed, NotStated or NoProfile.");
    }
}

/// <summary>Advice-records R39: the lines of the lists.</summary>
internal static class AdviceRecordLists
{
    public const string NoDecision = "None";

    /// <summary>One page of <paramref name="records"/>, which are all of one Tenant, with the filters of
    /// <paramref name="request"/>.</summary>
    public static async Task<PagedList<AdviceRecordLineDto>> PageAsync(
        IApplicationDbContext db, IQueryable<AdviceRecord> records, IAdviceRecordListQuery request, CancellationToken cancellationToken)
    {
        var query = await FilteredAsync(db, records.AsNoTracking(), request, cancellationToken);
        var total = await query.CountAsync(cancellationToken);
        return new PagedList<AdviceRecordLineDto>
        {
            Items = await LinesAsync(
                db, Sorted(query).Skip((request.Page - 1) * request.PageSize).Take(request.PageSize), cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }

    /// <summary>The records in preparation first, the one written last at the top; then the others, the one given last at the
    /// top.</summary>
    public static IQueryable<AdviceRecord> Sorted(IQueryable<AdviceRecord> records) => records
        .OrderBy(row => row.Status == AdviceRecordStatus.InPreparation ? 0 : 1)
        .ThenByDescending(row => row.Status == AdviceRecordStatus.InPreparation ? row.UpdatedAt : row.GivenAt)
        .ThenByDescending(row => row.Id);

    /// <summary>The lines of <paramref name="records"/>, in their order.</summary>
    public static async Task<IReadOnlyList<AdviceRecordLineDto>> LinesAsync(
        IApplicationDbContext db, IQueryable<AdviceRecord> records, CancellationToken cancellationToken)
    {
        var rows = await records.Select(row => new
        {
            row.Id,
            row.PublicId,
            Customer = db.Users.Where(user => user.Id == row.CustomerId)
                .Select(user => new PersonRefDto(user.PublicId, user.Name)).Single(),
            row.Status,
            row.Title,
            row.GivenOn,
            row.GivenByName,
            Recommendations = row.Recommendations.Count,
            Matches = row.Recommendations.Select(line => line.ProfileMatch).ToList(),
            Decision = row.Decisions.OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id)
                .Select(line => (AdviceOutcome?)line.Outcome).FirstOrDefault(),
            Replaced = row.Status == AdviceRecordStatus.Given
                       && db.AdviceRecords.Any(later =>
                           later.ReplacesAdviceRecordId == row.Id && later.Status == AdviceRecordStatus.Given),
            row.UpdatedAt
        }).ToListAsync(cancellationToken);
        var ids = rows.Where(row => row.Status == AdviceRecordStatus.InPreparation).Select(row => row.Id).ToList();
        var now = await MatchesNowAsync(db, db.AdviceRecords.Where(row => ids.Contains(row.Id)), cancellationToken);
        return rows.Select(row => new AdviceRecordLineDto(
            row.PublicId,
            row.Customer,
            row.Status.ToString(),
            row.Title,
            row.GivenOn,
            row.GivenByName,
            row.Recommendations,
            (now.GetValueOrDefault(row.Id) ?? row.Matches).OfType<ProfileMatch>().Distinct().Order()
                .Select(match => match.ToString()).ToList(),
            row.Decision?.ToString(),
            row.Replaced,
            row.UpdatedAt)).ToList();
    }

    private static async Task<IQueryable<AdviceRecord>> FilteredAsync(
        IApplicationDbContext db, IQueryable<AdviceRecord> query, IAdviceRecordListQuery request, CancellationToken cancellationToken)
    {
        if (AdviceRecordDocuments.Name<AdviceRecordStatus>(request.Status) is { } status)
        {
            query = query.Where(row => row.Status == status);
        }

        if (request.Decision == NoDecision)
        {
            query = query.Where(row => !row.Decisions.Any());
        }
        else if (AdviceRecordDocuments.Name<AdviceOutcome>(request.Decision) is { } outcome)
        {
            query = query.Where(row => row.Decisions
                .OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id)
                .Select(line => (AdviceOutcome?)line.Outcome).FirstOrDefault() == outcome);
        }

        if (AdviceRecordDocuments.Name<ProfileMatch>(request.ProfileMatch) is { } wanted)
        {
            // R24: nothing stores the match of a record in preparation, so those are compared at the read.
            var ids = (await MatchesNowAsync(
                    db, query.Where(row => row.Status == AdviceRecordStatus.InPreparation), cancellationToken))
                .Where(entry => entry.Value.Contains(wanted))
                .Select(entry => entry.Key)
                .ToList();
            query = query.Where(row => row.Recommendations.Any(line => line.ProfileMatch == wanted) || ids.Contains(row.Id));
        }

        return query;
    }

    /// <summary>R24: the profile matches of the moment of records in preparation, by internal id.</summary>
    private static async Task<Dictionary<int, List<ProfileMatch?>>> MatchesNowAsync(
        IApplicationDbContext db, IQueryable<AdviceRecord> records, CancellationToken cancellationToken)
    {
        var rows = await records.AsNoTracking()
            .Include(row => row.Recommendations)
            .Where(row => row.Recommendations.Any())
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var moment = await AdviceMoment.ReadAsync(db, rows[0].TenantId, rows, cancellationToken);
        return rows.ToDictionary(
            row => row.Id,
            row =>
            {
                var basis = moment.BasisOf(row);
                return row.Recommendations.Select(line => line.MatchIn(basis)).ToList();
            });
    }
}
