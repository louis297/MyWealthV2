using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R15: the current version of what the firm states about one Adviser, or version 0 while none was
/// written, with every version, the latest first.</summary>
public sealed record AdviserStatementDto(
    PersonRefDto Adviser,
    int Version,
    bool? FinancialAdviser,
    string? Reliability,
    int? ChangedIn,
    PersonRefDto? WrittenBy,
    DateTimeOffset? WrittenAt,
    IReadOnlyList<AdviserStatementVersionLineDto> Versions);

/// <summary>R15: one version by its number.</summary>
public sealed record AdviserStatementVersionDto(
    PersonRefDto Adviser,
    int Version,
    bool FinancialAdviser,
    string? Reliability,
    int ChangedIn,
    PersonRefDto WrittenBy,
    DateTimeOffset WrittenAt);

/// <summary>R15: the Adviser's own read, which does not say who wrote it.</summary>
public sealed record MyAdviserStatementDto(
    PersonRefDto Adviser,
    int Version,
    bool? FinancialAdviser,
    string? Reliability,
    int? ChangedIn,
    DateTimeOffset? WrittenAt,
    IReadOnlyList<AdviserStatementVersionLineDto> Versions);

/// <summary>R15: a line of the list of versions.</summary>
public sealed record AdviserStatementVersionLineDto(int Version, DateTimeOffset WrittenAt, bool Material)
{
    /// <summary>The latest first, from <paramref name="versions"/> with the first one first.</summary>
    internal static IReadOnlyList<AdviserStatementVersionLineDto> AllOf(IReadOnlyList<AdviserStatementVersion> versions) =>
        versions.Reverse().Select(version => new AdviserStatementVersionLineDto(version.Number, version.WrittenAt, version.Material)).ToList();
}
