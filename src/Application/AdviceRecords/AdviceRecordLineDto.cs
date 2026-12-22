using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: a line of a list. <see cref="GivenBy"/> is the name as it was at the give, and
/// <see cref="Decision"/> the outcome recorded last.</summary>
public sealed record AdviceRecordLineDto(
    Guid Id,
    PersonRefDto Customer,
    string Status,
    string Title,
    DateOnly? GivenOn,
    string? GivenBy,
    int Recommendations,
    IReadOnlyList<string> ProfileMatches,
    string? Decision,
    bool Replaced,
    DateTimeOffset UpdatedAt);
