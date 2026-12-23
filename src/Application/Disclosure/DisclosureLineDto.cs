using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R37: one disclosure line as the firm reads it, with the texts as the versions it names have
/// them. <paramref name="AdvisoryFeeSchedules"/> are those of the day of the line, and are left out when it does not name the
/// section Fees.</summary>
public sealed record DisclosureLineDto(
    Guid Id,
    DateOnly GivenOn,
    string Channel,
    bool InWriting,
    bool? WrittenOffered,
    string Firm,
    DisclosureLineStatementDto? Statement,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<AdvisoryFeeRatesOfDayDto>? AdvisoryFeeSchedules,
    DisclosureLineAdviserDto? Adviser,
    string? Note,
    PersonRefDto RecordedBy,
    DateTimeOffset RecordedAt,
    DisclosureAcknowledgementDto? Acknowledgement,
    DisclosureWithdrawalDto? Withdrawn);

/// <summary>R37: the version that was given, and the named sections in the order of R6.</summary>
public sealed record DisclosureLineStatementDto(int Version, IReadOnlyList<DisclosureLineSectionDto> Sections);

public sealed record DisclosureLineSectionDto(string Section, string Stage, string Text);

/// <summary>R37: the Adviser whose statement was given, with the name the line kept.</summary>
public sealed record DisclosureLineAdviserDto(Guid Id, string Name, int Version, bool FinancialAdviser, string? Reliability);

/// <summary>R21: that the Customer said they received it, as a person of the firm recorded it.</summary>
public sealed record DisclosureAcknowledgementDto(
    DateOnly On, string Channel, string? Note, PersonRefDto RecordedBy, DateTimeOffset RecordedAt);

/// <summary>R22.</summary>
public sealed record DisclosureWithdrawalDto(PersonRefDto By, DateTimeOffset At, string Note);
