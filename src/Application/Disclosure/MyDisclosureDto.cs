using System.Text.Json.Serialization;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R38: what the Customer was given, the latest day first. It says no state.</summary>
public sealed record MyDisclosuresDto(IReadOnlyList<MyDisclosureRowDto> Items);

/// <summary>R38: a line in force without its texts.</summary>
public sealed record MyDisclosureRowDto(
    Guid Id,
    DateOnly GivenOn,
    string Channel,
    bool InWriting,
    bool? WrittenOffered,
    int? StatementVersion,
    IReadOnlyList<string> Sections,
    MyDisclosureRowAdviserDto? Adviser,
    DateOnly? AcknowledgedOn);

public sealed record MyDisclosureRowAdviserDto(string Name, int Version);

/// <summary>R38: one line as the Customer reads it: what they were given, in the words of the version they were given. Not who
/// recorded it, not the firm's notes, and no id of a person.</summary>
public sealed record MyDisclosureDto(
    Guid Id,
    DateOnly GivenOn,
    string Channel,
    bool InWriting,
    bool? WrittenOffered,
    string Firm,
    DisclosureLineStatementDto? Statement,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<AdvisoryFeeRatesOfDayDto>? AdvisoryFeeSchedules,
    MyDisclosureAdviserDto? Adviser,
    MyDisclosureAcknowledgementDto? Acknowledgement);

public sealed record MyDisclosureAdviserDto(string Name, int Version, bool FinancialAdviser, string? Reliability);

public sealed record MyDisclosureAcknowledgementDto(DateOnly On, string Channel);
