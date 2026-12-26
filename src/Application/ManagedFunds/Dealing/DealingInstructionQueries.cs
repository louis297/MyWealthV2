using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R41: the instructions of the Accounts in the caller's scope, newest entered first.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record GetDealingInstructionsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? AccountId = null,
    Guid? CustomerId = null,
    Guid? ManagedFundId = null,
    string? Kind = null,
    string? Status = null,
    string? PricingDay = null,
    string? From = null,
    string? To = null,
    Guid? TenantId = null) : IRequest<PagedList<DealingInstructionDto>>
{
    internal static IReadOnlyList<string> Names(string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}

public class GetDealingInstructionsQueryValidator : AbstractValidator<GetDealingInstructionsQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<DealingInstructionStatus>();
    private static readonly string[] Kinds = Enum.GetNames<DealingInstructionKind>();

    public GetDealingInstructionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
        RuleFor(query => query.Kind)
            .Must(kind => string.IsNullOrWhiteSpace(kind) || Kinds.Contains(kind.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage("Kind must be Application or Redemption.");
        RuleFor(query => query.Status)
            .Must(status => GetDealingInstructionsQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        RuleFor(query => query.PricingDay).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"PricingDay {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
    }
}

public class GetDealingInstructionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDealingInstructionsQuery, PagedList<DealingInstructionDto>>
{
    public async Task<PagedList<DealingInstructionDto>> Handle(GetDealingInstructionsQuery request, CancellationToken cancellationToken)
    {
        var query = DealingInstructionReader.Scope(db, currentUser).AsNoTracking();
        if (request.AccountId is { } accountId)
        {
            query = query.Where(row => db.Accounts.Any(account => account.Id == row.AccountId && account.PublicId == accountId));
        }

        if (request.CustomerId is { } customerId)
        {
            query = query.Where(row => db.Accounts.Any(account => account.Id == row.AccountId
                && db.Users.Any(user => user.Id == account.CustomerId && user.PublicId == customerId)));
        }

        if (request.ManagedFundId is { } fundId)
        {
            query = query.Where(row => db.ManagedFunds.Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId));
        }

        if (!string.IsNullOrWhiteSpace(request.Kind))
        {
            var kind = Enum.Parse<DealingInstructionKind>(request.Kind.Trim(), ignoreCase: true);
            query = query.Where(row => row.Kind == kind);
        }

        var statuses = GetDealingInstructionsQuery.Names(request.Status)
            .Select(name => Enum.Parse<DealingInstructionStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        if (MarketDataDates.Parse(request.PricingDay) is { } pricingDay)
        {
            query = query.Where(row => row.PricingDay == pricingDay);
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(row => row.EnteredAt >= start);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(row => row.EnteredAt < end);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.EnteredAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<DealingInstructionDto>
        {
            Items = await DealingInstructionReader.ItemsAsync(db, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-dealing R42: one instruction in the caller's scope.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record GetDealingInstructionByIdQuery(Guid Id, Guid? TenantId = null) : IRequest<DealingInstructionDetailDto>;

public class GetDealingInstructionByIdQueryValidator : AbstractValidator<GetDealingInstructionByIdQuery>
{
    public GetDealingInstructionByIdQueryValidator() =>
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
}

public class GetDealingInstructionByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetDealingInstructionByIdQuery, DealingInstructionDetailDto>
{
    public async Task<DealingInstructionDetailDto> Handle(GetDealingInstructionByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await DealingInstructionReader.Scope(db, currentUser).AsNoTracking()
                      .SingleOrDefaultAsync(item => item.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("Dealing instruction", request.Id);
        return await DealingInstructionReader.DetailAsync(db, currentUser, row, time.GetUtcNow(), cancellationToken);
    }
}
