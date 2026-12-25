using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.SafekeepingAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.CustodianReconciliations;

/// <summary>The safekeeping account, or the fund safekeeping account, of a run or an overview entry (in-kind-transfers R59;
/// managed-funds R33).</summary>
public sealed record CustodianReconciliationAccountDto(
    Guid Id, string Currency, string CustodianName, string AccountName, string AccountNumber, bool IsActive);

public sealed record CustodianReconciliationFeedDto(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

public sealed record CustodianReconciliationInstrumentDto(Guid Id, string Symbol, string Name);

public sealed record CustodianReconciliationLineDto(
    CustodianReconciliationInstrumentDto? Instrument,
    string Symbol,
    decimal CustodianQuantity,
    decimal PlatformQuantity,
    decimal Difference,
    decimal NotProcessed,
    decimal UnsettledTrades,
    decimal Suspense,
    decimal UnbookedFills,
    decimal Unexplained,
    string Class);

/// <summary>R59: a run without its lines and feed status.</summary>
public class CustodianReconciliationListItemDto
{
    public required Guid Id { get; init; }

    /// <summary>Null on a run of a fund safekeeping account (managed-funds R33).</summary>
    public required CustodianReconciliationAccountDto? SafekeepingAccount { get; init; }

    /// <summary>Null on a run of a safekeeping account of the Customers' pool.</summary>
    public required CustodianReconciliationAccountDto? FundSafekeepingAccount { get; init; }

    /// <summary>The fund of the run; null in the Customers' pool.</summary>
    public required Guid? ManagedFundId { get; init; }

    public required string? ManagedFundName { get; init; }

    /// <summary>The account at the custodian the run is of, of either kind.</summary>
    [JsonIgnore]
    public CustodianReconciliationAccountDto CustodianAccount => SafekeepingAccount ?? FundSafekeepingAccount!;

    public required string Trigger { get; init; }

    public required DateTimeOffset RanAt { get; init; }

    public required PersonRefDto? RanBy { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset? PositionsAt { get; init; }

    public required int BreakCount { get; init; }

    public required int TimingCount { get; init; }

    public required int AgreedCount { get; init; }

    public required int TransfersInFlight { get; init; }

    public required int FillsNotDelivered { get; init; }
}

/// <summary>R59, §8.1: a run with every line.</summary>
public sealed class CustodianReconciliationDto : CustodianReconciliationListItemDto
{
    public required CustodianReconciliationFeedDto Feed { get; init; }

    public required IReadOnlyList<CustodianReconciliationLineDto> Lines { get; init; }
}

/// <summary>One entry of the overview, of a safekeeping account or of a fund safekeeping account (managed-funds R33).</summary>
public sealed record CustodianReconciliationOverviewDto(
    CustodianReconciliationAccountDto? SafekeepingAccount,
    CustodianReconciliationAccountDto? FundSafekeepingAccount,
    Guid? ManagedFundId,
    string? ManagedFundName,
    CustodianFeedDto? CustodianFeed,
    CustodianReconciliationListItemDto? Latest);

internal static class CustodianReconciliationReader
{
    public static int CurrentTenantId(ICurrentUser currentUser) => currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");

    public static CustodianReconciliationAccountDto Account(SafekeepingAccount row) =>
        new(row.PublicId, row.Currency, row.CustodianName, row.AccountName, row.AccountNumber, row.IsActive);

    public static async Task<List<CustodianReconciliationListItemDto>> ToListItemsAsync(
        IApplicationDbContext db, IReadOnlyList<CustodianReconciliation> runs, CancellationToken cancellationToken)
    {
        var (accounts, funds, people) = await LookupsAsync(db, runs, cancellationToken);
        SafekeepingAccount Of(CustodianReconciliation run) => accounts[run.SafekeepingAccountId];
        PoolFund? FundOf(CustodianReconciliation run) => Of(run).ManagedFundId is int fundId ? funds[fundId] : null;
        return runs.Select(run => (CustodianReconciliationListItemDto)Fill(new CustodianReconciliationListItemDto
        {
            Id = run.PublicId,
            SafekeepingAccount = FundOf(run) is null ? Account(Of(run)) : null,
            FundSafekeepingAccount = FundOf(run) is null ? null : Account(Of(run)),
            ManagedFundId = FundOf(run)?.Id,
            ManagedFundName = FundOf(run)?.Name,
            Trigger = run.Trigger.ToString(),
            RanAt = run.RanAt,
            RanBy = run.RanByUserId is int by ? people[by] : null,
            Status = run.Status.ToString(),
            PositionsAt = run.PositionsAt,
            BreakCount = run.BreakCount,
            TimingCount = run.TimingCount,
            AgreedCount = run.AgreedCount,
            TransfersInFlight = run.TransfersInFlight,
            FillsNotDelivered = run.FillsNotDelivered
        })).ToList();
    }

    public static async Task<CustodianReconciliationDto> ToDtoAsync(
        IApplicationDbContext db, CustodianReconciliation run, CancellationToken cancellationToken)
    {
        var (accounts, funds, people) = await LookupsAsync(db, [run], cancellationToken);
        var account = accounts[run.SafekeepingAccountId];
        var fund = account.ManagedFundId is int fundId ? funds[fundId] : null;
        var instrumentIds = run.Lines.Where(line => line.InstrumentId is not null).Select(line => line.InstrumentId!.Value).ToList();
        var instruments = await db.Instruments.AsNoTracking().Where(row => instrumentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => new CustodianReconciliationInstrumentDto(row.PublicId, row.Symbol, row.Name), cancellationToken);
        return new CustodianReconciliationDto
        {
            Id = run.PublicId,
            SafekeepingAccount = fund is null ? Account(account) : null,
            FundSafekeepingAccount = fund is null ? null : Account(account),
            ManagedFundId = fund?.Id,
            ManagedFundName = fund?.Name,
            Trigger = run.Trigger.ToString(),
            RanAt = run.RanAt,
            RanBy = run.RanByUserId is int by ? people[by] : null,
            Status = run.Status.ToString(),
            PositionsAt = run.PositionsAt,
            BreakCount = run.BreakCount,
            TimingCount = run.TimingCount,
            AgreedCount = run.AgreedCount,
            TransfersInFlight = run.TransfersInFlight,
            FillsNotDelivered = run.FillsNotDelivered,
            Feed = new CustodianReconciliationFeedDto(run.FeedLastSucceededAt, run.FeedLastFailedAt, run.FeedLastFailure?.ToString()),
            Lines = run.Lines.OrderBy(line => line.Position).Select(line => new CustodianReconciliationLineDto(
                line.InstrumentId is int instrument ? instruments.GetValueOrDefault(instrument) : null,
                line.Symbol, line.CustodianQuantity, line.PlatformQuantity, line.Difference, line.NotProcessed, line.UnsettledTrades,
                line.Suspense, line.UnbookedFills, line.Unexplained, line.Class.ToString())).ToList()
        };
    }

    private static CustodianReconciliationListItemDto Fill(CustodianReconciliationListItemDto item) => item;

    private static async Task<(Dictionary<int, SafekeepingAccount> Accounts, Dictionary<int, PoolFund> Funds, Dictionary<int, PersonRefDto> People)>
        LookupsAsync(IApplicationDbContext db, IReadOnlyList<CustodianReconciliation> runs, CancellationToken cancellationToken)
    {
        var accountIds = runs.Select(run => run.SafekeepingAccountId).Distinct().ToList();
        var userIds = runs.Where(run => run.RanByUserId is not null).Select(run => run.RanByUserId!.Value).Distinct().ToList();
        var accounts = await db.SafekeepingAccounts.AsNoTracking().Where(row => accountIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var funds = await PoolRecords.FundsAsync(db, accounts.Values.Select(row => row.ManagedFundId), cancellationToken);
        var people = await db.Users.AsNoTracking().Where(row => userIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => new PersonRefDto(row.PublicId, row.Name), cancellationToken);
        return (accounts, funds, people);
    }
}

/// <summary>R58: "Run now" for one active safekeeping account of the current Tenant, or for one active fund safekeeping account
/// (managed-funds R33).</summary>
[Authorize(Policy = Policies.CustodianReconciliationsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class RunCustodianReconciliationCommand : IRequest<Guid>
{
    public Guid? SafekeepingAccountId { get; init; }

    public Guid? FundSafekeepingAccountId { get; init; }

    /// <summary>No caller names a tenant (R1).</summary>
    public Guid? TenantId { get; init; }
}

public sealed class RunCustodianReconciliationCommandValidator : AbstractValidator<RunCustodianReconciliationCommand>
{
    public RunCustodianReconciliationCommandValidator()
    {
        RuleFor(command => command.SafekeepingAccountId).NotEmpty().When(command => command.FundSafekeepingAccountId is null);
        RuleFor(command => command.FundSafekeepingAccountId)
            .Null().When(command => command.SafekeepingAccountId is not null).WithMessage(PoolRecords.NotBothSafekeeping);
        RuleFor(command => command.TenantId).Null().WithMessage("TenantId cannot be set.");
    }
}

public sealed class RunCustodianReconciliationCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, IReconcileSafekeepingAccount reconcile)
    : IRequestHandler<RunCustodianReconciliationCommand, Guid>
{
    public async Task<Guid> Handle(RunCustodianReconciliationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = CustodianReconciliationReader.CurrentTenantId(currentUser);
        var account = await db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking()
            .Named(request.SafekeepingAccountId, request.FundSafekeepingAccountId)
            .SingleOrDefaultAsync(row => row.TenantId == tenantId, cancellationToken);
        if (account is null)
        {
            throw request.FundSafekeepingAccountId is { } ofFund
                ? new NotFoundException("Fund safekeeping account", ofFund)
                : new NotFoundException("Safekeeping account", request.SafekeepingAccountId!.Value);
        }

        if (!account.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(
                    account.ManagedFundId is null
                        ? nameof(RunCustodianReconciliationCommand.SafekeepingAccountId)
                        : nameof(RunCustodianReconciliationCommand.FundSafekeepingAccountId),
                    "Only an active safekeeping account can be reconciled.")
            ]);
        }

        var person = currentUser.Person ?? throw new NotFoundException("User", "current");
        return await reconcile.RunAsync(account.Id, ReconciliationTrigger.Manual, person.Id, cancellationToken);
    }
}

/// <summary>R59: one entry per safekeeping account of the Tenant, and per fund safekeeping account of it (managed-funds R33),
/// that is active or has a run.</summary>
[Authorize(Policy = Policies.CustodianReconciliationsManage)]
public sealed record GetCustodianReconciliationOverviewQuery(Guid? TenantId = null) : IRequest<PagedList<CustodianReconciliationOverviewDto>>;

public sealed class GetCustodianReconciliationOverviewQueryValidator : AbstractValidator<GetCustodianReconciliationOverviewQuery>
{
    public GetCustodianReconciliationOverviewQueryValidator() =>
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
}

public sealed class GetCustodianReconciliationOverviewQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustodianReconciliationOverviewQuery, PagedList<CustodianReconciliationOverviewDto>>
{
    public async Task<PagedList<CustodianReconciliationOverviewDto>> Handle(
        GetCustodianReconciliationOverviewQuery request, CancellationToken cancellationToken)
    {
        var tenantId = CustodianReconciliationReader.CurrentTenantId(currentUser);
        var accounts = await db.SafekeepingAccounts.AsNoTracking()
            .Where(row => row.TenantId == tenantId
                          && (row.IsActive || db.CustodianReconciliations.Any(run => run.TenantId == tenantId && run.SafekeepingAccountId == row.Id)))
            .OrderBy(row => row.Currency).ThenByDescending(row => row.IsActive).ThenByDescending(row => row.Created).ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var ids = accounts.Select(row => row.Id).ToList();
        var funds = await PoolRecords.FundsAsync(db, accounts.Select(row => row.ManagedFundId), cancellationToken);
        var cursors = await db.CustodianFeedCursors.AsNoTracking().Where(row => ids.Contains(row.SafekeepingAccountId))
            .ToDictionaryAsync(row => row.SafekeepingAccountId, cancellationToken);
        var latestIds = await db.CustodianReconciliations.AsNoTracking()
            .Where(row => row.TenantId == tenantId && ids.Contains(row.SafekeepingAccountId))
            .GroupBy(row => row.SafekeepingAccountId)
            .Select(group => group.OrderByDescending(row => row.RanAt).ThenByDescending(row => row.Id).Select(row => row.Id).First())
            .ToListAsync(cancellationToken);
        var latestRuns = await db.CustodianReconciliations.AsNoTracking().Where(row => latestIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var latest = (await CustodianReconciliationReader.ToListItemsAsync(db, latestRuns, cancellationToken))
            .Zip(latestRuns).ToDictionary(pair => pair.Second.SafekeepingAccountId, pair => pair.First);
        var items = accounts.Select(account =>
        {
            var fund = account.ManagedFundId is int fundId ? funds[fundId] : null;
            return new CustodianReconciliationOverviewDto(
                fund is null ? CustodianReconciliationReader.Account(account) : null,
                fund is null ? null : CustodianReconciliationReader.Account(account),
                fund?.Id,
                fund?.Name,
                CustodianFeedDto.From(cursors.GetValueOrDefault(account.Id)),
                latest.GetValueOrDefault(account.Id));
        }).ToList();
        return new PagedList<CustodianReconciliationOverviewDto> { Items = items, Page = 1, PageSize = Math.Max(items.Count, 1), TotalCount = items.Count };
    }
}

/// <summary>R59: the current Tenant's runs, newest first.</summary>
[Authorize(Policy = Policies.CustodianReconciliationsManage)]
public sealed record GetCustodianReconciliationsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? SafekeepingAccountId = null,
    string? Status = null,
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? TenantId = null,
    Guid? FundSafekeepingAccountId = null) : IRequest<PagedList<CustodianReconciliationListItemDto>>
{
    internal static IReadOnlyList<string> StatusNames(string? status) =>
        string.IsNullOrWhiteSpace(status) ? [] : status.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}

public sealed class GetCustodianReconciliationsQueryValidator : AbstractValidator<GetCustodianReconciliationsQuery>
{
    private static readonly string[] Names = Enum.GetNames<CustodianReconciliationStatus>();

    public GetCustodianReconciliationsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
        RuleFor(query => query.FundSafekeepingAccountId)
            .Null().When(query => query.SafekeepingAccountId is not null).WithMessage(PoolRecords.NotBothSafekeeping);
        RuleFor(query => query.Status)
            .Must(status => GetCustodianReconciliationsQuery.StatusNames(status).All(name => Names.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Names)}, comma-separated.");
        RuleFor(query => query.To)
            .Must((query, to) => query.From is null || to is null || to >= query.From)
            .WithMessage("To must not be before From.");
    }
}

public sealed class GetCustodianReconciliationsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustodianReconciliationsQuery, PagedList<CustodianReconciliationListItemDto>>
{
    public async Task<PagedList<CustodianReconciliationListItemDto>> Handle(GetCustodianReconciliationsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = CustodianReconciliationReader.CurrentTenantId(currentUser);
        var query = db.CustodianReconciliations.AsNoTracking().Where(row => row.TenantId == tenantId);
        if (request.SafekeepingAccountId is not null || request.FundSafekeepingAccountId is not null)
        {
            var named = db.SafekeepingAccounts.Named(request.SafekeepingAccountId, request.FundSafekeepingAccountId).Select(account => account.Id);
            query = query.Where(row => named.Contains(row.SafekeepingAccountId));
        }

        var statuses = GetCustodianReconciliationsQuery.StatusNames(request.Status)
            .Select(name => Enum.Parse<CustodianReconciliationStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        // UTC days on ranAt: from <= ranAt < to + 1 day.
        if (request.From is DateOnly from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(row => row.RanAt >= start);
        }

        if (request.To is DateOnly to)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(row => row.RanAt < end);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var runs = await query.OrderByDescending(row => row.RanAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedList<CustodianReconciliationListItemDto>
        {
            Items = await CustodianReconciliationReader.ToListItemsAsync(db, runs, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>R59: one run of the current Tenant with every line.</summary>
[Authorize(Policy = Policies.CustodianReconciliationsManage)]
public sealed record GetCustodianReconciliationByIdQuery(Guid Id) : IRequest<CustodianReconciliationDto>;

public sealed class GetCustodianReconciliationByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustodianReconciliationByIdQuery, CustodianReconciliationDto>
{
    public async Task<CustodianReconciliationDto> Handle(GetCustodianReconciliationByIdQuery request, CancellationToken cancellationToken)
    {
        var tenantId = CustodianReconciliationReader.CurrentTenantId(currentUser);
        var run = await db.CustodianReconciliations.AsNoTracking().Include(row => row.Lines)
                      .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("Custodian reconciliation", request.Id);
        return await CustodianReconciliationReader.ToDtoAsync(db, run, cancellationToken);
    }
}
