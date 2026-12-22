using System.Text.Json.Serialization;

namespace MyWealthV2.Application.Portfolios;

public sealed record RebalanceAccountHandleDto(Guid AccountId, Guid Handle);

public sealed record RebalanceAcceptedDto(Guid JobId, IReadOnlyList<RebalanceAccountHandleDto> Accounts);

/// <summary>Rebalances R25: the assignment item, with its newest rebalance. Advice-assignments R18, R20: a holder of
/// <c>advice.read</c> and a Customer also read <c>advice</c>, each in a form of its own; for any other caller it is left
/// out.</summary>
[JsonDerivedType(typeof(AccountPortfolioDto))]
[JsonDerivedType(typeof(AccountPortfolioWithAdviceDto))]
[JsonDerivedType(typeof(CustomerAccountPortfolioDto))]
public record AccountPortfolioDto(
    Guid AccountId,
    Guid PortfolioId,
    string Status,
    Guid AssignmentId,
    DateTimeOffset AssignedAt,
    AccountRebalanceDto? Rebalance);

public sealed record AccountPortfolioWithAdviceDto : AccountPortfolioDto
{
    public AccountPortfolioWithAdviceDto(AccountPortfolioDto item, AssignmentAdviceDto advice)
        : base(item) => Advice = advice;

    public AssignmentAdviceDto Advice { get; }
}

/// <summary>Advice-assignments R20: <see cref="Advice"/> is null unless the link reads <c>Follows</c>, and nothing says
/// why.</summary>
public sealed record CustomerAccountPortfolioDto : AccountPortfolioDto
{
    public CustomerAccountPortfolioDto(AccountPortfolioDto item, CustomerAssignmentAdviceDto? advice)
        : base(item) => Advice = advice;

    public CustomerAssignmentAdviceDto? Advice { get; }
}

/// <summary>Rebalances R25: <see cref="Failure"/> is set on a <c>Failed</c> or <c>Incomplete</c> rebalance.</summary>
public sealed record AccountRebalanceDto(
    Guid Id,
    string Status,
    Rebalances.RebalanceFailureDto? Failure,
    DateTimeOffset ProposedAt,
    DateTimeOffset? EndedAt);
