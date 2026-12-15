namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R42: <c>GET …/due-diligence/screening</c>.</summary>
public sealed record ScreeningReadDto(
    ScreeningProviderDto? Provider,
    bool ApprovalWaits,
    int? RepeatDays,
    bool Screened,
    IReadOnlyList<ScreeningPartyDto> Parties);

/// <summary>R42: the Tenant's connection, with the country of its provider; null for both when the connection is not
/// configured on this host.</summary>
public sealed record ScreeningProviderDto(string Connection, string? Country, string? CountryName);

/// <summary>R42: one party of the record.</summary>
public sealed record ScreeningPartyDto(
    Guid Id,
    bool Screened,
    ScreeningItemDto? Covering,
    ScreeningItemDto? Pending,
    IReadOnlyList<ScreeningHitDto> Hits)
{
    /// <summary>Due-diligence-entities R32: whether the party is under due diligence, and so asked to be screened.</summary>
    [System.Text.Json.Serialization.JsonPropertyOrder(-1)]
    public bool UnderDueDiligence { get; init; }
}

/// <summary>§8.1: the name and the date of birth a screening screened.</summary>
public sealed record ScreenedDto(string? FirstName, string? MiddleNames, string FamilyName, DateOnly DateOfBirth);

/// <summary>§8.1: a person of the firm, with the name as it was then.</summary>
public sealed record ScreeningPersonDto(Guid Id, string Name);

/// <summary>§8.1: a screening. <see cref="Hits"/> is set on the screening read, <see cref="Results"/> on the list of
/// R43; the other is left out.</summary>
public sealed record ScreeningItemDto(
    Guid Id,
    Guid Party,
    string Kind,
    string Status,
    string? Trigger,
    ScreenedDto Screened,
    int Submission,
    bool CoversParticulars,
    string? Connection,
    DateTimeOffset RequestedAt,
    ScreeningPersonDto? RequestedBy,
    int Attempts,
    DateTimeOffset? LastAttemptAt,
    string? LastFailure,
    DateTimeOffset? AnsweredAt,
    string? Reference,
    bool MoreHits,
    string? Searched,
    DateOnly? SearchedOn,
    ScreeningPersonDto? SearchedBy)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Guid>? Hits { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ScreeningResultDto>? Results { get; init; }
}

/// <summary>R43: what an answer carried for a hit, as it was.</summary>
public sealed record ScreeningResultDto(
    Guid Hit,
    string Kind,
    string Name,
    DateOnly? DateOfBirth,
    string? Country,
    string ListName,
    string? Detail,
    int? Score);

/// <summary>§8.1: a hit. <see cref="Actions"/> is left out on the list of the firm (R44), where
/// <see cref="Customer"/> is set.</summary>
public sealed record ScreeningHitDto(
    Guid Id,
    Guid Party,
    string Kind,
    string Source,
    string Name,
    DateOnly? DateOfBirth,
    string? Country,
    string? CountryName,
    string ListName,
    string? Detail,
    int? Score,
    string Status,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    bool? InLatestAnswer,
    Guid? Restriction,
    string RowVersion)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ScreeningHitActionDto>? Actions { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScreeningCustomerDto? Customer { get; init; }
}

/// <summary>R30: an action on a hit; <see cref="By"/> is null for a reopening by an answer (R31).</summary>
public sealed record ScreeningHitActionDto(string Action, ScreeningPersonDto? By, DateTimeOffset At, string? Note);

/// <summary>R44: the Customer of a hit on the list of the firm.</summary>
public sealed record ScreeningCustomerDto(Guid Id, string Name);
