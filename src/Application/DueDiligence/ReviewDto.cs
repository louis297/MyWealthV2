using System.Text.Json.Serialization;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review §8.1: a person and their name as it was kept.</summary>
public sealed record ReviewPersonDto(Guid? Id, string Name);

/// <summary>Due-diligence-review §8.1: how a reason was closed. <c>submission</c> for an approval, <c>decision</c> for
/// a no-update decision.</summary>
public sealed record ReviewClosedDto(string How, ReviewPersonDto By, DateTimeOffset At, int? Submission, Guid? Decision);

/// <summary>Due-diligence-review §8.1: a review reason. <see cref="Detail"/> is the detail of its kind, or null.</summary>
public record ReviewReasonDto(
    Guid Id,
    string Kind,
    string Status,
    DateTimeOffset RaisedAt,
    ReviewPersonDto? RaisedBy,
    string? Note,
    int Submission,
    object? Detail,
    int? AnsweredBy,
    ReviewClosedDto? Closed);

/// <summary>Due-diligence-review R39: a reason on the list of the firm, with its Customer.</summary>
public sealed record ReviewReasonOfFirmDto(
    Guid Id,
    string Kind,
    string Status,
    DateTimeOffset RaisedAt,
    ReviewPersonDto? RaisedBy,
    string? Note,
    int Submission,
    object? Detail,
    int? AnsweredBy,
    ReviewClosedDto? Closed,
    ReviewCustomerDto Customer)
    : ReviewReasonDto(Id, Kind, Status, RaisedAt, RaisedBy, Note, Submission, Detail, AnsweredBy, Closed);

/// <summary>Due-diligence-review R39: the Customer of a reason.</summary>
public sealed record ReviewCustomerDto(Guid Id, string Name);

/// <summary>§8.1: the detail of <c>ScheduledReview</c>.</summary>
public sealed record ScheduledReviewDetailDto(DateOnly DueOn);

/// <summary>§8.1: the detail of <c>TaxResidencyChanged</c>.</summary>
public sealed record TaxResidencyDetailDto(string From, string To);

/// <summary>§8.1: the detail of <c>BankAccountName</c>.</summary>
public sealed record BankAccountNameDetailDto(Guid NominatedBankAccount);

/// <summary>§8.1: the detail of <c>ScreeningMatch</c>.</summary>
public sealed record ScreeningMatchDetailDto(Guid Hit, string HitKind);

/// <summary>§8.1: the detail of <c>EvidenceWithdrawn</c>.</summary>
public sealed record EvidenceWithdrawnDetailDto(Guid Verification);

/// <summary>§8.1: the detail of <c>RiskRatingNotOnList</c>.</summary>
public sealed record RiskRatingNotOnListDetailDto(string RiskRating);
