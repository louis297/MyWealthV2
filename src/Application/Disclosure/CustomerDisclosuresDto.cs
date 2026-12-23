using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R36: what a Customer has been given, worked out at the read, and every line.</summary>
public sealed record CustomerDisclosuresDto(
    int StatementVersion,
    string NatureAndScope,
    string Advice,
    IReadOnlyList<SectionDisclosureDto> Sections,
    AdviserDisclosureDto Adviser,
    IReadOnlyList<DisclosureLineRowDto> Lines);

/// <summary>R25, R36: a section that has a text in the current version. <paramref name="Changes"/> are the versions after the
/// given one that changed it materially.</summary>
[JsonDerivedType(typeof(FeesDisclosureDto))]
public record SectionDisclosureDto(
    string Section,
    string Stage,
    string State,
    int ChangedIn,
    SectionGivenDto? Given,
    IReadOnlyList<SectionChangeDto> Changes);

/// <summary>R28: the section Fees, with the first day of the latest advisory fee schedule in effect that the Customer was not
/// shown, or none.</summary>
public sealed record FeesDisclosureDto(
    string Section,
    string Stage,
    string State,
    int ChangedIn,
    SectionGivenDto? Given,
    IReadOnlyList<SectionChangeDto> Changes,
    [property: JsonPropertyOrder(1)] DateOnly? FeeScheduleChangedOn)
    : SectionDisclosureDto(Section, Stage, State, ChangedIn, Given, Changes);

public sealed record SectionGivenDto(Guid LineId, int StatementVersion, DateOnly GivenOn);

public sealed record SectionChangeDto(int Version, DateTimeOffset WrittenAt, string? ChangeNote);

/// <summary>R26, R36: the statement of the Customer's Adviser, version 0 with no values when the firm has written none.</summary>
public sealed record AdviserDisclosureDto(
    PersonRefDto Person,
    int Version,
    bool? FinancialAdviser,
    string? Reliability,
    string State,
    int? ChangedIn,
    AdviserGivenDto? Given);

public sealed record AdviserGivenDto(Guid LineId, int AdviserVersion, DateOnly GivenOn);

/// <summary>R36: a line without its texts.</summary>
public sealed record DisclosureLineRowDto(
    Guid Id,
    DateOnly GivenOn,
    string Channel,
    bool InWriting,
    bool? WrittenOffered,
    int? StatementVersion,
    IReadOnlyList<string> Sections,
    DisclosureLineRowAdviserDto? Adviser,
    DateOnly? AcknowledgedOn,
    bool Withdrawn,
    PersonRefDto RecordedBy,
    DateTimeOffset RecordedAt);

public sealed record DisclosureLineRowAdviserDto(Guid Id, string Name, int Version);
