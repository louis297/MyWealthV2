using System.Text.Json;
using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R37: the review of the advice of a Customer. <see cref="Reasons"/> are the open ones, the oldest
/// first; <see cref="Records"/> those that are looked at, the one given last first.</summary>
public sealed record AdviceReviewDto(
    bool Due,
    DateTimeOffset? DueSince,
    DateTimeOffset? CheckedAt,
    DateTimeOffset? LastDecisionAt,
    IReadOnlyList<AdviceReviewReasonDto> Reasons,
    IReadOnlyList<ReviewedAdviceRecordDto> Records,
    ReviewedRiskProfileDto? RiskProfile);

/// <summary>R33, R37: a record that is looked at, with the day it was last reviewed and the day of its next review.</summary>
public sealed record ReviewedAdviceRecordDto(
    Guid Id, string Title, DateOnly GivenOn, DateOnly LastReviewedOn, DateOnly? NextReviewOn);

/// <summary>R14, R37: the current assessment, with the day it is asked again.</summary>
public sealed record ReviewedRiskProfileDto(Guid AssessmentId, string Profile, DateOnly StatedOn, DateOnly? ReviewOn);

/// <summary>Advice-review §8.1: an advice review reason. <see cref="Customer"/> is on the list of the firm only.</summary>
public record AdviceReviewReasonDto(
    Guid Id,
    string Kind,
    string Status,
    DateTimeOffset RaisedAt,
    PersonRefDto? RaisedBy,
    string? Note,
    ReasonAdviceRecordDto? AdviceRecord,
    ReasonAccountDto? Account,
    JsonElement? Detail,
    AdviceReviewClosedDto? Closed);

/// <summary>R40: a reason on the list of the firm, with its Customer.</summary>
public sealed record AdviceReviewReasonOfFirmDto : AdviceReviewReasonDto
{
    public AdviceReviewReasonOfFirmDto(AdviceReviewReasonDto item, PersonRefDto customer)
        : base(item) => Customer = customer;

    public PersonRefDto Customer { get; }
}

public sealed record ReasonAdviceRecordDto(Guid Id, string Title, DateOnly? GivenOn);

public sealed record ReasonAccountDto(Guid Id, string Name);

/// <summary>R26 to R29: how, by whom and when; the record for <c>NewAdvice</c>, the decision for <c>Decision</c>.</summary>
public sealed record AdviceReviewClosedDto(
    string How, AdviceReviewCloserDto By, DateTimeOffset At, ClosingAdviceRecordDto? AdviceRecord, Guid? Decision);

public sealed record AdviceReviewCloserDto(Guid? Id, string Name);

public sealed record ClosingAdviceRecordDto(Guid Id, string Title);
