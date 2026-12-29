using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R33, §8.1: a quarter end of a fund that is a multi-rate PIE.</summary>
public sealed record PieQuarterEndDto(
    DateOnly QuarterEnd, DateOnly QuarterStart, bool Disregarded, string State, IReadOnlyList<PieRequirementDto> Requirements);

/// <summary>Fund-limits R21, R33: a requirement on a quarter end. <c>Kind</c>, <c>Status</c> and the measures are <c>null</c> for a breach that a
/// person recorded, which has a <c>Title</c>.</summary>
public sealed record PieRequirementDto(
    string? Kind, Guid? BreachId, string? Title, string? Status, decimal? Measured, int? Min, int? Max, string? Outcome, string State, DateOnly? RemedyBy);

/// <summary>Fund-limits R34: the state of the latest quarter end, on the item of the fund.</summary>
public sealed record PieRequirementsStateDto(DateOnly QuarterEnd, string State);

/// <summary>Fund-limits R20 to R22, R33: the quarter ends of the fund, the latest first; none for a fund that is no multi-rate PIE
/// yet.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundPieRequirementsQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedList<PieQuarterEndDto>>;

public class GetFundPieRequirementsQueryValidator : AbstractValidator<GetFundPieRequirementsQuery>
{
    public GetFundPieRequirementsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundPieRequirementsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundPieRequirementsQuery, PagedList<PieQuarterEndDto>>
{
    public async Task<PagedList<PieQuarterEndDto>> Handle(GetFundPieRequirementsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var ends = await PieQuarterEndReader.ReadAsync(db, fund, cancellationToken);
        return new PagedList<PieQuarterEndDto>
        {
            Items = [.. ends.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).Select(Item)],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = ends.Count
        };
    }

    private static PieQuarterEndDto Item(PieQuarterEnd end) => new(
        end.QuarterEnd, end.QuarterStart, end.Disregarded, end.State.ToString(),
        [
            .. end.Requirements.Select(row => new PieRequirementDto(
                row.Line?.Kind.ToString(), row.Breach?.PublicId, row.Breach?.Title, row.Line?.Status.ToString(),
                FundLimitMeasures.Of(row.Line?.Kind, row.Line?.Measured), row.Line?.Min, row.Line?.Max, row.Breach?.CurrentAssessment?.Outcome.ToString(),
                row.State.ToString(), row.RemedyBy))
        ]);
}

/// <summary>Fund-limits R20: what the quarter ends of a fund are worked out from.</summary>
internal static class PieQuarterEndReader
{
    /// <summary>The latest first.</summary>
    public static async Task<IReadOnlyList<PieQuarterEnd>> ReadAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken)
    {
        if (await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken) is not { } settings)
        {
            return [];
        }

        var days = PieQuarterEnds.DaysOf(settings.MultiRatePieFrom, settings.MultiRatePieTo, fund.LimitsCheckedThrough).ToList();
        if (days.Count == 0)
        {
            return [];
        }

        var checks = await FundLimitReader.Checks(db, fund).Where(row => days.Contains(row.Date))
            .Include(row => row.Lines).ThenInclude(line => line.Breach).ThenInclude(breach => breach!.Assessments)
            .ToListAsync(cancellationToken);
        var recorded = await FundLimitReader.Breaches(db, fund).Include(row => row.Assessments)
            .Where(row => row.Source == LimitBreachSource.Recorded && row.Group == FundLimitGroup.PieRequirement)
            .ToListAsync(cancellationToken);
        return PieQuarterEnds.Of(checks, recorded, settings.MultiRatePieFrom, settings.MultiRatePieTo, fund.LimitsCheckedThrough);
    }

    /// <summary>R34: the latest quarter end; none for a fund with no quarter end.</summary>
    public static async Task<PieRequirementsStateDto?> LatestAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken) =>
        (await ReadAsync(db, fund, cancellationToken)).Select(row => new PieRequirementsStateDto(row.QuarterEnd, row.State.ToString())).FirstOrDefault();
}
