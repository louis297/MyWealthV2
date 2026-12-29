using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>The breaches of a fund that wait for something (docs/features/fund-limits.md R34).</summary>
internal readonly record struct FundLimitBreachCounts(int Open, int Unassessed);

/// <summary>What the reads of the limits of a fund share (docs/features/fund-limits.md R31 to R34). Every query names the Tenant of the fund: a
/// SystemAdmin and the <c>worker</c> read it too.</summary>
internal static class FundLimitReader
{
    public static IQueryable<FundLimitCheck> Checks(IApplicationDbContext db, ManagedFund fund) =>
        db.FundLimitChecks.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    public static IQueryable<FundLimitBreach> Breaches(IApplicationDbContext db, ManagedFund fund) =>
        db.FundLimitBreaches.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    /// <summary>R34: how many breaches of each fund are open, and how many nobody assessed or withdrew.</summary>
    public static async Task<IReadOnlyDictionary<int, FundLimitBreachCounts>> CountsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        (await db.FundLimitBreaches.AsNoTracking()
            .Where(row => fundIds.Contains(row.ManagedFundId) && row.Status != LimitBreachStatus.Withdrawn)
            .Select(row => new
            {
                row.ManagedFundId,
                Open = row.Status == LimitBreachStatus.Open,
                Assessed = db.FundLimitBreachAssessments.Any(said => said.FundLimitBreachId == row.Id)
            })
            .Where(row => row.Open || !row.Assessed)
            .ToListAsync(cancellationToken))
        .GroupBy(row => row.ManagedFundId)
        .ToDictionary(rows => rows.Key, rows => new FundLimitBreachCounts(rows.Count(row => row.Open), rows.Count(row => !row.Assessed)));

    /// <summary>R32: a breach that is loaded with its assessments, as the list has it.</summary>
    public static FundLimitBreachSummaryDto Summary(FundLimitBreach breach, DateOnly today)
    {
        var current = breach.CurrentAssessment;
        return new FundLimitBreachSummaryDto
        {
            Id = breach.PublicId,
            Source = breach.Source.ToString(),
            Group = breach.Group.ToString(),
            Kind = breach.Kind?.ToString(),
            Category = breach.Category?.ToString(),
            Title = breach.Title,
            Status = breach.Status.ToString(),
            EndReason = breach.EndReason?.ToString(),
            FirstDay = breach.FirstDay,
            LastDay = breach.LastDay,
            Days = breach.Days(today),
            FirstMeasured = FundLimitMeasures.Of(breach.Kind, breach.FirstMeasured),
            LastMeasured = FundLimitMeasures.Of(breach.Kind, breach.LastMeasured),
            PeakMeasured = FundLimitMeasures.Of(breach.Kind, breach.PeakMeasured),
            Min = breach.Min,
            Max = breach.Max,
            FoundAt = breach.FoundAt,
            Assessed = current is not null,
            Outcome = current?.Outcome.ToString(),
            AwareOn = current?.AwareOn
        };
    }

    /// <summary>R32, §8.1: a breach that is loaded with its assessments, by itself.</summary>
    public static async Task<FundLimitBreachDto> ItemAsync(
        IApplicationDbContext db, ManagedFund fund, FundLimitBreach breach, DateOnly today, CancellationToken cancellationToken)
    {
        var personIds = breach.Assessments.Select(row => (int?)row.AssessedByUserId).Append(breach.RecordedByUserId).Append(breach.WithdrawnByUserId)
            .OfType<int>().Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        var (summary, current) = (Summary(breach, today), breach.CurrentAssessment);
        return new FundLimitBreachDto
        {
            Id = summary.Id,
            Source = summary.Source,
            Group = summary.Group,
            Kind = summary.Kind,
            Category = summary.Category,
            Title = summary.Title,
            Status = summary.Status,
            EndReason = summary.EndReason,
            FirstDay = summary.FirstDay,
            LastDay = summary.LastDay,
            Days = summary.Days,
            FirstMeasured = summary.FirstMeasured,
            LastMeasured = summary.LastMeasured,
            PeakMeasured = summary.PeakMeasured,
            Min = summary.Min,
            Max = summary.Max,
            FoundAt = summary.FoundAt,
            Assessed = summary.Assessed,
            Outcome = summary.Outcome,
            AwareOn = summary.AwareOn,
            Description = breach.Description,
            NetAssetValueOnFirstDay = breach.NetAssetValueOnFirstDay,
            Currency = fund.BaseCurrency.Trim(),
            RecordedBy = breach.RecordedByUserId is { } recordedBy ? new UnitPricePersonDto(people[recordedBy], breach.RecordedByName!) : null,
            Withdrawn = breach.WithdrawnByUserId is { } withdrawnBy
                ? new FundLimitBreachWithdrawalDto(
                    breach.WithdrawnReason!, new UnitPricePersonDto(people[withdrawnBy], breach.WithdrawnByName!), breach.WithdrawnAt!.Value)
                : null,
            Assessments =
            [
                .. breach.Assessments.Reverse().Select(row => new FundLimitBreachAssessmentDto(
                    row.PublicId, row.Outcome.ToString(), row.AwareOn, row.Cause, row.Reason, row.CorrectionSteps, row.PreventionSteps, row.Timeframe,
                    row.ReportedOn, new UnitPricePersonDto(people[row.AssessedByUserId], row.AssessedByName), row.AssessedAt, row.Id == current!.Id))
            ],
            RowVersion = Convert.ToBase64String(breach.RowVersion ?? [])
        };
    }
}
