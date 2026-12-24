using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R40: the Customer's own item of advice they were given: the staff item without the firm's part, the
/// ids of people, who wrote it and what a write works with.</summary>
public sealed record MyAdviceRecordDto(
    Guid Id,
    string Status,
    string Title,
    AdviceScopeDto? Scope,
    AdviceRecordRefDto? Replaces,
    AdviceRecordRefDto? ReplacedBy,
    string? ChangeFromEarlier,
    AdviceFactFindDto? FactFind,
    MyAdviceRiskProfileDto? RiskProfile,
    FactFindNetWorthDto? NetWorth,
    IReadOnlyList<MyAdviceRecommendationDto> Recommendations,
    IReadOnlyList<MyAdviceProjectionDto> Projections,
    string? OtherAdvice,
    MyAdviceGivenDto? Given,
    MyAdviceDecisionDto? Decision,
    IReadOnlyList<MyAdviceDecisionDto> Decisions,
    MyAdviceDocumentDto? Document,
    DateTimeOffset UpdatedAt);

/// <summary>The risk profile the advice rested on. That its assessment was withdrawn since is the firm's to say.</summary>
public sealed record MyAdviceRiskProfileDto(Guid AssessmentId, DateOnly StatedOn, string Profile, string? ProfileDescription);

/// <summary>A recommendation as it was given, so with nothing that it still needs.</summary>
public sealed record MyAdviceRecommendationDto(
    Guid Id,
    AdviceAccountDto? Account,
    string Action,
    MyAdvicePortfolioDto? Portfolio,
    AdviceHeldPortfolioDto? HeldPortfolio,
    IReadOnlyList<AdviceGoalDto> Goals,
    string? Reasons,
    string? Benefits,
    string? Risks,
    string? Alternatives,
    string? WhatChanges,
    string? DepartureReason,
    string? ProfileMatch);

/// <summary>The portfolio as it was. Who of the firm stated what it is for is the firm's to say.</summary>
public sealed record MyAdvicePortfolioDto(
    Guid Id,
    string Name,
    string BaseCurrency,
    string? Description,
    string? Objective,
    IReadOnlyList<SuitedProfileDto> SuitedProfiles,
    DateTimeOffset? PurposeStatedAt,
    IReadOnlyList<PortfolioLineDto> Lines,
    AssetMixDto AssetMix);

/// <summary>Goal-projections R33: a projection as it was given, so with nothing that it still needs.</summary>
public sealed record MyAdviceProjectionDto(
    GoalProjectionGoalDto Goal,
    string Currency,
    IReadOnlyList<GoalProjectionAccountDto> Accounts,
    decimal? OtherAmount,
    decimal? ContributionPerYear,
    string ReturnProfile,
    int? SpendingYears,
    GoalProjectionResultDto? Result);

public sealed record MyAdviceGivenDto(DateOnly On, string Channel, DateTimeOffset At, string By, string Adviser);

/// <summary>A decision without the check of the Customer's understanding, which is the firm's note about its own conduct.</summary>
public sealed record MyAdviceDecisionDto(string Outcome, DateOnly DecidedOn, string Channel, string? Note, DateTimeOffset RecordedAt);
