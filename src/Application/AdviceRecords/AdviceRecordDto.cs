using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R37, R38: the staff item. While a record is in preparation what it rests on is that of the moment;
/// once it is given it is what the record keeps. <see cref="Document"/> is the file made for it (advice-document R31), or
/// <c>null</c>.</summary>
public sealed record AdviceRecordDto(
    Guid Id,
    string Status,
    string Title,
    AdviceScopeDto? Scope,
    AdviceRecordRefDto? Replaces,
    AdviceRecordRefDto? ReplacedBy,
    string? ChangeFromEarlier,
    AdviceFactFindDto? FactFind,
    AdviceRiskProfileDto? RiskProfile,
    FactFindNetWorthDto? NetWorth,
    IReadOnlyList<AdviceRecommendationDto> Recommendations,
    IReadOnlyList<GoalProjectionDto> Projections,
    string? OtherAdvice,
    AdviceConductDto? Conduct,
    AdviceRecordDisclosureDto? Disclosure,
    IReadOnlyList<string> Missing,
    AdviceGivenDto? Given,
    AdviceDecisionDto? Decision,
    IReadOnlyList<AdviceDecisionDto> Decisions,
    AdviceWithdrawalDto? Withdrawn,
    AdviceDocumentDto? Document,
    PersonRefDto? UpdatedBy,
    DateTimeOffset UpdatedAt,
    string RowVersion);

/// <summary>R10: the nature and scope.</summary>
public sealed record AdviceScopeDto(string? Text, string? Limits, DateOnly? ExplainedOn);

/// <summary>R16, R34: another advice record of the same Customer.</summary>
public sealed record AdviceRecordRefDto(Guid Id, string Title, DateOnly? GivenOn);

/// <summary>R27: the version of the fact find by its number, with the parts it lacks.</summary>
public sealed record AdviceFactFindDto(int Version, IReadOnlyList<string> Missing);

/// <summary>R27, R29: the assessment, and whether it was withdrawn since.</summary>
public sealed record AdviceRiskProfileDto(
    Guid AssessmentId, DateOnly StatedOn, string Profile, string? ProfileDescription, bool Withdrawn);

/// <summary>R15: the firm's part, which the Customer does not read.</summary>
public sealed record AdviceConductDto(string? Conflicts, string? ExtraCare);

/// <summary>Advice-disclosure R31: whether the Customer was given the first stage of the firm's disclosure: of the moment while
/// the record is in preparation, of the day of the advice once it is given. The Customer does not read it.</summary>
public sealed record AdviceRecordDisclosureDto(string NatureAndScope);

/// <summary>R11 to R13, R22: a recommendation. <see cref="Account"/> is <c>null</c> for a new account.</summary>
public sealed record AdviceRecommendationDto(
    Guid Id,
    AdviceAccountDto? Account,
    string Action,
    AdvicePortfolioDto? Portfolio,
    AdviceHeldPortfolioDto? HeldPortfolio,
    IReadOnlyList<AdviceGoalDto> Goals,
    string? Reasons,
    string? Benefits,
    string? Risks,
    string? Alternatives,
    string? WhatChanges,
    string? DepartureReason,
    string? ProfileMatch,
    IReadOnlyList<string> Missing);

public sealed record AdviceAccountDto(Guid Id, string Name, string Currency);

/// <summary>R27: the portfolio the account followed.</summary>
public sealed record AdviceHeldPortfolioDto(Guid Id, string Name);

/// <summary>R38: a goal with the name that the version of the fact find gives it. The name is <c>null</c> when a write of the
/// fact find dropped the goal and no version names it any more.</summary>
public sealed record AdviceGoalDto(Guid Id, string? Name);

/// <summary>R27: a portfolio as its read gives it (portfolio-purpose R26), without what an assignment works with. This is also
/// the shape a given record keeps. One that was given before the person was kept has none.</summary>
public sealed record AdvicePortfolioDto(
    Guid Id,
    string Name,
    string BaseCurrency,
    string? Description,
    string? Objective,
    IReadOnlyList<SuitedProfileDto> SuitedProfiles,
    DateTimeOffset? PurposeStatedAt,
    PurposeStatedByDto? PurposeStatedBy,
    IReadOnlyList<PortfolioLineDto> Lines,
    AssetMixDto AssetMix)
{
    internal static AdvicePortfolioDto From(PortfolioDto portfolio) => new(
        portfolio.Id,
        portfolio.Name,
        portfolio.BaseCurrency,
        portfolio.Description,
        portfolio.Objective,
        portfolio.SuitedProfiles,
        portfolio.PurposeStatedAt,
        portfolio.PurposeStatedBy,
        portfolio.Lines,
        portfolio.AssetMix);
}

/// <summary>R27: when, how and by whom the advice was given, with the names as they were then.</summary>
public sealed record AdviceGivenDto(DateOnly On, string Channel, DateTimeOffset At, PersonRefDto By, PersonRefDto Adviser);

/// <summary>R32: what the Customer decided, as a person of the firm heard it.</summary>
public sealed record AdviceDecisionDto(
    string Outcome,
    DateOnly DecidedOn,
    string Channel,
    string Understanding,
    string? Note,
    PersonRefDto RecordedBy,
    DateTimeOffset RecordedAt);

/// <summary>R35.</summary>
public sealed record AdviceWithdrawalDto(PersonRefDto By, DateTimeOffset At, string Note);
