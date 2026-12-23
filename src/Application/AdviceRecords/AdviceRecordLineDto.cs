using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: a line of a list. <see cref="GivenBy"/> is the name as it was at the give, and
/// <see cref="Decision"/> the outcome recorded last. <see cref="Disclosure"/> is the state of the first stage of the Customer's
/// disclosure, or null for a record that was given before the platform kept it (advice-disclosure R31).</summary>
public sealed record AdviceRecordLineDto(
    Guid Id,
    PersonRefDto Customer,
    string Status,
    string Title,
    DateOnly? GivenOn,
    string? GivenBy,
    int Recommendations,
    IReadOnlyList<string> ProfileMatches,
    string? Disclosure,
    string? Decision,
    bool Replaced,
    AdviceDocumentDto? Document,
    DateTimeOffset UpdatedAt);

/// <summary>Advice-records R40: a line of the Customer's own list, without the state of the disclosure, which is a word for the
/// firm (advice-disclosure R31, R38).</summary>
public sealed record MyAdviceRecordLineDto(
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
    MyAdviceDocumentDto? Document,
    DateTimeOffset UpdatedAt);
