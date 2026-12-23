using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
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

    /// <summary>Advice-disclosure R31: the state of the first stage of the Customer's disclosure.</summary>
    string? Disclosure { get; }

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
        RuleFor(query => query.Disclosure)
            .Must(state => state is null || AdviceRecordDocuments.Name<StageState>(state) is not null)
            .WithMessage("Disclosure must be Complete or Incomplete.");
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
            row.TenantId,
            Customer = db.Users.Where(user => user.Id == row.CustomerId)
                .Select(user => new PersonRefDto(user.PublicId, user.Name)).Single(),
            row.Status,
            row.Title,
            row.GivenOn,
            row.GivenByName,
            Recommendations = row.Recommendations.Count,
            Matches = row.Recommendations.Select(line => line.ProfileMatch).ToList(),
            row.DisclosureState,
            Decision = row.Decisions.OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id)
                .Select(line => (AdviceOutcome?)line.Outcome).FirstOrDefault(),
            Replaced = row.Status == AdviceRecordStatus.Given
                       && db.AdviceRecords.Any(later =>
                           later.ReplacesAdviceRecordId == row.Id && later.Status == AdviceRecordStatus.Given),
            row.UpdatedAt
        }).ToListAsync(cancellationToken);
        var ids = rows.Where(row => row.Status == AdviceRecordStatus.InPreparation).Select(row => row.Id).ToList();
        var now = await NowAsync(db, db.AdviceRecords.Where(row => ids.Contains(row.Id)), cancellationToken);
        var given = rows.Where(row => row.Status != AdviceRecordStatus.InPreparation).Select(row => row.PublicId).ToList();
        var documents = await AdviceDocuments.ForRecordsAsync(
            db, rows.Select(row => row.TenantId).FirstOrDefault(), given, cancellationToken);
        return rows.Select(row =>
        {
            var ofNow = now.GetValueOrDefault(row.Id);
            return new AdviceRecordLineDto(
                row.PublicId,
                row.Customer,
                row.Status.ToString(),
                row.Title,
                row.GivenOn,
                row.GivenByName,
                row.Recommendations,
                (ofNow?.Matches ?? row.Matches).OfType<ProfileMatch>().Distinct().Order().Select(match => match.ToString()).ToList(),
                (ofNow?.Disclosure ?? row.DisclosureState)?.ToString(),
                row.Decision?.ToString(),
                row.Replaced,
                documents.GetValueOrDefault(row.PublicId)?.ToDto(),
                row.UpdatedAt);
        }).ToList();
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

        var wantedMatch = AdviceRecordDocuments.Name<ProfileMatch>(request.ProfileMatch);
        var wantedState = AdviceRecordDocuments.Name<StageState>(request.Disclosure);
        if (wantedMatch is null && wantedState is null)
        {
            return query;
        }

        // R24: nothing stores the match or the disclosure of a record in preparation, so those are compared at the read.
        var now = await NowAsync(
            db, query.Where(row => row.Status == AdviceRecordStatus.InPreparation), cancellationToken);
        if (wantedMatch is { } match)
        {
            var ids = Ids(entry => entry.Matches.Contains(match));
            query = query.Where(row => row.Recommendations.Any(line => line.ProfileMatch == match) || ids.Contains(row.Id));
        }

        if (wantedState is { } state)
        {
            var ids = Ids(entry => entry.Disclosure == state);
            query = query.Where(row => row.DisclosureState == state || ids.Contains(row.Id));
        }

        return query;

        List<int> Ids(Func<RestsNow, bool> holds) => now.Where(entry => holds(entry.Value)).Select(entry => entry.Key).ToList();
    }

    /// <summary>R24: what a line of a record in preparation says as things are now.</summary>
    private sealed record RestsNow(IReadOnlyList<ProfileMatch?> Matches, StageState Disclosure);

    /// <summary>R24: the same of each of <paramref name="records"/>, which are in preparation, by internal id.</summary>
    private static async Task<Dictionary<int, RestsNow>> NowAsync(
        IApplicationDbContext db, IQueryable<AdviceRecord> records, CancellationToken cancellationToken)
    {
        var rows = await records.AsNoTracking().Include(row => row.Recommendations).ToListAsync(cancellationToken);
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
                return new RestsNow(row.Recommendations.Select(line => line.MatchIn(basis)).ToList(), basis.Disclosure);
            });
    }
}
