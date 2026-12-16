using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Users;

/// <summary>Due-diligence-decision R42: what the Customer item and list carry of a Customer's due diligence record, and
/// the filters by its status and by the status of its current submission (R48).</summary>
internal static class CustomerStates
{
    public const string NoneName = "None";

    /// <summary>The names <c>dueDiligenceStatus</c> takes, in the order of R42.</summary>
    public static readonly string[] DueDiligenceStatusNames =
    [
        NoneName,
        nameof(DueDiligenceSubmissionStatus.InPreparation),
        nameof(DueDiligenceSubmissionStatus.Submitted),
        nameof(DueDiligenceSubmissionStatus.Declined),
        nameof(DueDiligenceSubmissionStatus.Approved)
    ];

    public static readonly string DueDiligenceStatusMessage =
        $"DueDiligenceStatus must be one or more of {string.Join(", ", DueDiligenceStatusNames)}, comma-separated.";

    public static readonly string DueDiligenceSubmissionStatusMessage =
        $"DueDiligenceSubmissionStatus must be one or more of {string.Join(", ", DueDiligenceStatusNames)}, comma-separated.";

    /// <summary>The names of a comma-separated filter, each trimmed; none when the filter is not sent.</summary>
    public static IReadOnlyList<string> Names(string? filter) =>
        filter is null ? [] : filter.Split(',').Select(name => name.Trim()).ToList();

    public static bool IsDueDiligenceFilter(string? filter) =>
        filter is null || Names(filter).All(name => DueDiligenceStatusNames.Contains(name, StringComparer.Ordinal));

    /// <summary>A filter <see cref="IsDueDiligenceFilter"/> took: whether it names <c>None</c>, and the statuses of a
    /// record it names.</summary>
    public static (bool IncludeNone, List<DueDiligenceSubmissionStatus> Statuses) ParseDueDiligence(string filter)
    {
        var names = Names(filter);
        return (names.Contains(NoneName),
            names.Where(name => name != NoneName).Select(Enum.Parse<DueDiligenceSubmissionStatus>).Distinct().ToList());
    }

    /// <summary>The state of the record of each of <paramref name="customerIds"/>; a Customer with no record is
    /// <see cref="CustomerDueDiligenceDto.None"/>.</summary>
    public static async Task<IReadOnlyDictionary<int, CustomerDueDiligenceDto>> DueDiligenceAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> customerIds,
        CancellationToken cancellationToken)
    {
        var records = await db.DueDiligenceRecords.AsNoTracking()
            .Where(record => customerIds.Contains(record.CustomerId))
            .Select(record => new { record.CustomerId, record.Status, record.ChangeStatus, record.StatusAt })
            .ToListAsync(cancellationToken);
        // Due-diligence-review R40: a record with an open review reason is due.
        var due = (await db.DueDiligenceRecords.AsNoTracking()
                .Where(record => customerIds.Contains(record.CustomerId)
                                 && db.DueDiligenceReviewReasons.Any(reason =>
                                     reason.RecordId == record.Id && reason.Status == ReviewReasonStatus.Open))
                .Select(record => record.CustomerId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var states = records.ToDictionary(
            record => record.CustomerId,
            record => new CustomerDueDiligenceDto(record.Status.ToString(), record.ChangeStatus?.ToString(), record.StatusAt)
            {
                ReviewDue = due.Contains(record.CustomerId)
            });
        return customerIds.Distinct().ToDictionary(
            id => id,
            id => states.GetValueOrDefault(id) ?? CustomerDueDiligenceDto.None);
    }

    /// <summary>Due-diligence-file-and-register R10: the day of the end in force of each Customer of
    /// <paramref name="customerIds"/> that has one.</summary>
    public static Task<Dictionary<int, DateOnly?>> EndsInForceAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> customerIds, CancellationToken cancellationToken) =>
        db.BusinessRelationshipEnds.AsNoTracking().IgnoreQueryFilters()
            .Where(end => customerIds.Contains(end.CustomerId) && end.WithdrawnAt == null)
            .ToDictionaryAsync(end => end.CustomerId, end => (DateOnly?)end.EndedOn, cancellationToken);
}
