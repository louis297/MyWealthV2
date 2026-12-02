using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R28: a Tenant's runs, newest start first. A TenantAdmin reads the current Tenant's; a
/// SystemAdmin names one.</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsRead)]
public record GetAdvisoryFeeRunsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? TenantId = null,
    string? Trigger = null,
    string? From = null,
    string? To = null) : IRequest<PagedList<AdvisoryFeeRunDto>>;

public class GetAdvisoryFeeRunsQueryValidator : AbstractValidator<GetAdvisoryFeeRunsQuery>
{
    public GetAdvisoryFeeRunsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set; the tenant is the caller's.");
        });
        RuleFor(query => query.Trigger)
            .Must(trigger => AdvisoryFeeRunReader.TryParseTriggers(trigger, out _))
            .WithMessage("Trigger must be Scheduled, Manual or AccountClosure, comma-separated.");
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
    }
}

public class GetAdvisoryFeeRunsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdvisoryFeeRunsQuery, PagedList<AdvisoryFeeRunDto>>
{
    public async Task<PagedList<AdvisoryFeeRunDto>> Handle(GetAdvisoryFeeRunsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = await AdvisoryFeeRunReader.TenantIdAsync(db, currentUser, request.TenantId, cancellationToken);
        AdvisoryFeeRunReader.TryParseTriggers(request.Trigger, out var triggers);
        var query = db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking().Where(run => run.TenantId == tenantId);
        if (triggers.Count > 0)
        {
            query = query.Where(run => triggers.Contains(run.Trigger));
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(run => run.ThroughDate >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(run => run.ThroughDate <= to);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var runs = await query.OrderByDescending(run => run.StartedAt).ThenByDescending(run => run.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedList<AdvisoryFeeRunDto>
        {
            Items = await AdvisoryFeeRunReader.ItemsAsync(db, runs, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Advisory-fee-accrual R28: one run of the current Tenant (TenantAdmin) or of any Tenant (SystemAdmin).</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsRead)]
public record GetAdvisoryFeeRunByIdQuery(Guid Id) : IRequest<AdvisoryFeeRunDto>;

public class GetAdvisoryFeeRunByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdvisoryFeeRunByIdQuery, AdvisoryFeeRunDto>
{
    public async Task<AdvisoryFeeRunDto> Handle(GetAdvisoryFeeRunByIdQuery request, CancellationToken cancellationToken)
    {
        var query = db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking().Where(run => run.PublicId == request.Id);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(run => run.TenantId == currentUser.TenantId);
        }

        var run = await query.SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("AdvisoryFeeRun", request.Id);
        return (await AdvisoryFeeRunReader.ItemsAsync(db, [run], cancellationToken)).Single();
    }
}

internal static class AdvisoryFeeRunReader
{
    /// <summary>R28: one or more trigger names, comma-separated; a number or an unknown name is refused.</summary>
    public static bool TryParseTriggers(string? value, out List<AdvisoryFeeRunTrigger> triggers)
    {
        triggers = [];
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        foreach (var part in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, out _)
                || !Enum.TryParse<AdvisoryFeeRunTrigger>(part, ignoreCase: false, out var trigger)
                || !Enum.IsDefined(trigger))
            {
                return false;
            }

            triggers.Add(trigger);
        }

        return true;
    }

    /// <summary>R28: the caller's Tenant, or for a SystemAdmin the one named (unknown → 404).</summary>
    public static async Task<int> TenantIdAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid? tenantPublicId,
        CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            return currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        }

        return await db.Tenants.IgnoreQueryFilters().Where(tenant => tenant.PublicId == tenantPublicId)
                   .Select(tenant => (int?)tenant.Id).SingleOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException("Tenant", tenantPublicId!);
    }

    /// <summary>R28: the items, with the person who ran each and the rows it stored summed per currency.</summary>
    public static async Task<IReadOnlyList<AdvisoryFeeRunDto>> ItemsAsync(
        IApplicationDbContext db,
        IReadOnlyList<AdvisoryFeeRun> runs,
        CancellationToken cancellationToken)
    {
        var personIds = runs.Where(run => run.RanByUserId is not null).Select(run => run.RanByUserId!.Value).Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .Select(user => new { user.Id, user.PublicId, user.Name })
            .ToDictionaryAsync(user => user.Id, cancellationToken);
        // Advisory-fee-at-closure R15: the Account of a run with the trigger AccountClosure.
        var accountIds = runs.Where(run => run.AccountId is not null).Select(run => run.AccountId!.Value).Distinct().ToList();
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => accountIds.Contains(account.Id))
            .ToDictionaryAsync(account => account.Id, account => account.PublicId, cancellationToken);
        var runIds = runs.Select(run => run.Id).ToList();
        var totals = (await (
                from accrual in db.AdvisoryFeeAccruals.IgnoreQueryFilters()
                join account in db.Accounts.IgnoreQueryFilters() on accrual.AccountId equals account.Id
                where runIds.Contains(accrual.AdvisoryFeeRunId)
                group accrual by new { accrual.AdvisoryFeeRunId, account.Currency }
                into rows
                select new
                {
                    RunId = rows.Key.AdvisoryFeeRunId,
                    rows.Key.Currency,
                    Days = rows.Count(),
                    Amount = rows.Sum(row => row.Amount)
                })
            .ToListAsync(cancellationToken))
            .ToLookup(total => total.RunId);
        // Advisory-fee-collection R30: the charges each run wrote and the Fee Transactions whose source is the run.
        var charged = (await db.AdvisoryFeeCharges.IgnoreQueryFilters().AsNoTracking()
                .Where(charge => runIds.Contains(charge.AdvisoryFeeRunId))
                .GroupBy(charge => new { charge.AdvisoryFeeRunId, charge.Currency })
                .Select(rows => new { RunId = rows.Key.AdvisoryFeeRunId, rows.Key.Currency, Amount = rows.Sum(row => row.Amount) })
                .ToListAsync(cancellationToken))
            .ToDictionary(row => (row.RunId, row.Currency.Trim()), row => row.Amount);
        var runIdsByPublicId = runs.ToDictionary(run => run.PublicId, run => run.Id);
        var runPublicIds = runIdsByPublicId.Keys.Select(id => (Guid?)id).ToList();
        var collected = (await (
                    from detail in db.TransactionFeeDetails.IgnoreQueryFilters().AsNoTracking()
                    join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on detail.TransactionId equals transaction.Id
                    where transaction.SourceKind == TransactionSourceKind.AdvisoryFeeRun
                          && runPublicIds.Contains(transaction.SourcePublicId)
                          && detail.Kind == FeeKind.Advisory
                    group detail by new { transaction.SourcePublicId, detail.Currency }
                    into rows
                    select new { rows.Key.SourcePublicId, rows.Key.Currency, Amount = rows.Sum(row => row.FeeAmount) })
                .ToListAsync(cancellationToken))
            .ToDictionary(row => (runIdsByPublicId[row.SourcePublicId!.Value], row.Currency.Trim()), row => row.Amount);
        return runs.Select(run => new AdvisoryFeeRunDto(
                run.PublicId,
                run.ThroughDate,
                // Advisory-fee-at-closure R15: a closure bills every day it accrued.
                run.Trigger == AdvisoryFeeRunTrigger.AccountClosure
                    ? run.ThroughDate
                    : BillingPeriod.LastEndOnOrBefore(run.ThroughDate),
                run.Trigger.ToString(),
                run.RanByUserId is { } id && people.TryGetValue(id, out var person)
                    ? new AdvisoryFeeRunPersonDto(person.PublicId, person.Name)
                    : null,
                run.AccountId is { } accountId ? accounts[accountId] : null,
                run.StartedAt,
                run.CompletedAt,
                run.AccountsProcessed,
                run.AccountsFailed,
                run.DaysAccrued,
                run.DaysIncomplete,
                run.ChargesCreated,
                run.CollectionsPosted,
                TotalsOf(run.Id, totals[run.Id].Select(total => (total.Currency, total.Days, total.Amount)), charged, collected)))
            .ToList();
    }

    /// <summary>R28, advisory-fee-collection R30: one total per currency the run accrued, charged or collected in.</summary>
    private static List<AdvisoryFeeRunTotalDto> TotalsOf(
        int runId,
        IEnumerable<(string Currency, int Days, decimal Amount)> accrued,
        IReadOnlyDictionary<(int RunId, string Currency), decimal> charged,
        IReadOnlyDictionary<(int RunId, string Currency), decimal> collected)
    {
        var accruedByCurrency = accrued.ToDictionary(total => total.Currency.Trim(), StringComparer.Ordinal);
        var currencies = accruedByCurrency.Keys
            .Concat(charged.Keys.Where(key => key.RunId == runId).Select(key => key.Currency))
            .Concat(collected.Keys.Where(key => key.RunId == runId).Select(key => key.Currency))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(currency => currency, StringComparer.Ordinal);
        return currencies.Select(currency => new AdvisoryFeeRunTotalDto(
                currency,
                accruedByCurrency.TryGetValue(currency, out var days) ? days.Days : 0,
                accruedByCurrency.TryGetValue(currency, out var amount) ? amount.Amount : 0m,
                charged.GetValueOrDefault((runId, currency)),
                collected.GetValueOrDefault((runId, currency))))
            .ToList();
    }
}
