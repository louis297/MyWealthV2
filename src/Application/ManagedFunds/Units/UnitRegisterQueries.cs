using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R44, R47: who holds the units of one managed fund, now or at the end of a day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitRegisterQuery(Guid FundId, int Page = 1, int PageSize = 20, string? Date = null, Guid? TenantId = null)
    : IRequest<UnitRegisterDto>;

public class GetUnitRegisterQueryValidator : AbstractValidator<GetUnitRegisterQuery>
{
    public GetUnitRegisterQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Date).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"Date {MarketDataDates.FormatMessage}");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitRegisterQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetUnitRegisterQuery, UnitRegisterDto>
{
    public async Task<UnitRegisterDto> Handle(GetUnitRegisterQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var day = MarketDataDates.Parse(request.Date);
        var lines = db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(line => line.TenantId == fund.TenantId && line.ManagedFundId == fund.Id && (day == null || line.Date <= day));
        var onIssue = await lines.SumAsync(line => line.Kind == UnitRegisterLineKind.Issue ? line.Units : -line.Units, cancellationToken);
        var units = lines
            .GroupBy(line => line.AccountId)
            .Select(group => new
            {
                AccountId = group.Key,
                Units = group.Sum(line => line.Kind == UnitRegisterLineKind.Issue ? line.Units : -line.Units),
                First = group.Min(line => line.Date),
                Last = group.Max(line => line.Date)
            });
        var holders =
            from holder in units
            join account in db.Accounts.IgnoreQueryFilters() on holder.AccountId equals account.Id
            join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            where holder.Units != 0m
            select new { holder, account, customer };
        var totalCount = await holders.CountAsync(cancellationToken);
        var page = await holders
            .OrderBy(row => row.customer.Name).ThenBy(row => row.account.Name).ThenBy(row => row.account.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new
            {
                AccountId = row.account.PublicId,
                AccountName = row.account.Name,
                CustomerKey = row.customer.Id,
                CustomerId = row.customer.PublicId,
                CustomerName = row.customer.Name,
                row.holder.Units,
                row.holder.First,
                row.holder.Last
            })
            .ToListAsync(cancellationToken);
        var addresses = await DueDiligenceReader.AddressesAsync(
            db, fund.TenantId, page.Select(row => row.CustomerKey).Distinct().ToList(), cancellationToken);
        return new UnitRegisterDto(
            fund.PublicId,
            day,
            onIssue,
            page.Select(row => new UnitHolderDto(
                    row.AccountId, row.AccountName, row.CustomerId, row.CustomerName, addresses.GetValueOrDefault(row.CustomerKey),
                    row.Units, row.First, row.Last))
                .ToList(),
            request.Page,
            request.PageSize,
            totalCount);
    }
}

/// <summary>Fund-units R45, R47: the lines of the register, newest day first, then newest recorded.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitRegisterLinesQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    Guid? AccountId = null,
    string? From = null,
    string? To = null,
    Guid? TenantId = null) : IRequest<PagedList<UnitRegisterLineDto>>;

public class GetUnitRegisterLinesQueryValidator : AbstractValidator<GetUnitRegisterLinesQuery>
{
    public GetUnitRegisterLinesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitRegisterLinesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetUnitRegisterLinesQuery, PagedList<UnitRegisterLineDto>>
{
    public async Task<PagedList<UnitRegisterLineDto>> Handle(GetUnitRegisterLinesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query =
            from line in db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
            join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            join transaction in db.Transactions.IgnoreQueryFilters() on line.TransactionId equals transaction.Id
            join instruction in db.DealingInstructions.IgnoreQueryFilters() on line.DealingInstructionId equals instruction.Id into instructions
            from instruction in instructions.DefaultIfEmpty()
            where line.TenantId == fund.TenantId && line.ManagedFundId == fund.Id
            select new
            {
                line,
                account,
                customer,
                TransactionId = transaction.PublicId,
                InstructionId = (Guid?)instruction.PublicId,
                PricingErrorId = (from compensation in db.PricingErrorCompensationLines.IgnoreQueryFilters()
                                  join error in db.PricingErrors.IgnoreQueryFilters() on compensation.PricingErrorId equals error.Id
                                  where compensation.Id == line.PricingErrorCompensationLineId
                                  select (Guid?)error.PublicId).SingleOrDefault(),
                TaxLineId = db.FundTaxLines.IgnoreQueryFilters()
                    .Where(tax => tax.Id == line.FundTaxLineId).Select(tax => (Guid?)tax.PublicId).SingleOrDefault()
            };
        if (request.AccountId is { } accountId)
        {
            query = query.Where(row => row.account.PublicId == accountId);
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.line.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.line.Date <= to);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(row => row.line.Date).ThenByDescending(row => row.line.RecordedAt).ThenByDescending(row => row.line.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new UnitRegisterLineDto(
                row.line.PublicId, row.account.PublicId, row.account.Name, row.customer.PublicId, row.customer.Name,
                row.line.Date, row.line.Kind.ToString(), row.line.Units, row.line.RecordedAt, row.line.Reason.ToString(),
                row.InstructionId, row.TransactionId, row.PricingErrorId, row.TaxLineId))
            .ToListAsync(cancellationToken);
        return new PagedList<UnitRegisterLineDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
