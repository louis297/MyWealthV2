using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.Portfolios;

public sealed record PortfolioRefDto(Guid Id, string Name);

/// <summary>Advice-assignments R18: the advice link of an assignment, with its status at the read. An assignment with no line
/// has <c>NoAdvice</c> and nothing else.</summary>
public sealed record AssignmentAdviceDto(
    string Status,
    LinkedRecommendationDto? Recommendation,
    LinkedAdviceRecordDto? AdviceRecord,
    string? Note,
    PersonRefDto? LinkedBy,
    DateTimeOffset? LinkedAt);

/// <summary>The portfolio is null for a <c>Remove</c>. Its name is the one of today.</summary>
public sealed record LinkedRecommendationDto(Guid Id, string Action, PortfolioRefDto? Portfolio);

/// <summary>Advice-assignments R18: the record of the recommendation as it is at the read.</summary>
public sealed record LinkedAdviceRecordDto(
    Guid Id, string Title, DateOnly GivenOn, string Status, bool Replaced, string? Decision);

/// <summary>Advice-assignments R20: what a Customer reads of a link that reads <c>Follows</c>.</summary>
public sealed record CustomerAssignmentAdviceDto(PortfolioNameDto Portfolio, AdviceRecordRefDto AdviceRecord);

public sealed record PortfolioNameDto(string Name);
