using System.Globalization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R42: a released fund update as an Adviser and a Customer read it.</summary>
public sealed record ReleasedFundUpdateDto(DateOnly QuarterEnd, DateTimeOffset ReleasedAt);

/// <summary>Fund-update R42: the current releases of a fund with a unit, the latest quarter end first. Everybody of the Tenant who may read
/// a fund to deal in reads the same.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record GetReleasedFundUpdatesQuery(Guid ManagedFundId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<ReleasedFundUpdateDto>>;

public class GetReleasedFundUpdatesQueryValidator : AbstractValidator<GetReleasedFundUpdatesQuery>
{
    public GetReleasedFundUpdatesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
    }
}

public class GetReleasedFundUpdatesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReleasedFundUpdatesQuery, PagedList<ReleasedFundUpdateDto>>
{
    public async Task<PagedList<ReleasedFundUpdateDto>> Handle(GetReleasedFundUpdatesQuery request, CancellationToken cancellationToken)
    {
        var fund = await ReleasedFundUpdates.FindFundAsync(db, currentUser, request.ManagedFundId, cancellationToken);
        var query = FundUpdateReleaseReader.Current(FundUpdateReleaseReader.Of(db, fund));
        return new PagedList<ReleasedFundUpdateDto>
        {
            Items = await query.OrderByDescending(row => row.QuarterEnd)
                .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(row => new ReleasedFundUpdateDto(row.QuarterEnd, row.ReleasedAt))
                .ToListAsync(cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-update R43: the PDF of the current release of a quarter end, and of no other execution.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record DownloadReleasedFundUpdateQuery(Guid ManagedFundId, string QuarterEnd, Guid? TenantId = null) : IRequest<ReleasedFundUpdatePdf>;

public sealed record ReleasedFundUpdatePdf(byte[] Content, string FileName);

public class DownloadReleasedFundUpdateQueryValidator : AbstractValidator<DownloadReleasedFundUpdateQuery>
{
    public DownloadReleasedFundUpdateQueryValidator() => RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
}

public class DownloadReleasedFundUpdateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, IReportFileStore files)
    : IRequestHandler<DownloadReleasedFundUpdateQuery, ReleasedFundUpdatePdf>
{
    public async Task<ReleasedFundUpdatePdf> Handle(DownloadReleasedFundUpdateQuery request, CancellationToken cancellationToken)
    {
        var fund = await ReleasedFundUpdates.FindFundAsync(db, currentUser, request.ManagedFundId, cancellationToken);
        var quarterEnd = MarketDataDates.Parse(request.QuarterEnd) ?? throw NotReleased();
        var key = await FundUpdateReleaseReader.Current(FundUpdateReleaseReader.Of(db, fund))
                      .Where(row => row.QuarterEnd == quarterEnd)
                      .Join(db.ReportExecutions, release => release.ReportExecutionId, execution => execution.Id, (_, execution) => execution.ResultStorageKey)
                      .SingleOrDefaultAsync(cancellationToken)
                  ?? throw NotReleased();
        var symbol = await db.Instruments.Where(row => row.ManagedFundId == fund.Id).Select(row => row.Symbol).SingleAsync(cancellationToken);
        return new ReleasedFundUpdatePdf(
            await files.ReadAsync(key, cancellationToken) ?? throw new ReportNotReadyException(),
            $"fund-update-{string.Concat(symbol.Where(char.IsAsciiLetterOrDigit))}-{quarterEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.pdf");

        NotFoundException NotReleased() => new("Fund update", request.QuarterEnd);
    }
}

internal static class ReleasedFundUpdates
{
    /// <summary>R42: a fund of the caller's Tenant that has a unit, Open or Closed.</summary>
    public static async Task<ManagedFund> FindFundAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid fundId, CancellationToken cancellationToken)
    {
        var tenantId = ManagedFundRules.TenantIdOf(currentUser);
        return await db.ManagedFunds.AsNoTracking()
                   .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == fundId && row.LaunchPrice != null, cancellationToken)
               ?? throw new NotFoundException("Managed fund", fundId);
    }
}
