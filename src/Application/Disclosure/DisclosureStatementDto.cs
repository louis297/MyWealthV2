using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R35: the current version of the disclosure statement of a Tenant, or version 0 while none was
/// written, with the advisory fee rates of the day and every version, the latest first.</summary>
public sealed record DisclosureStatementDto(
    int Version,
    DateTimeOffset? WrittenAt,
    string? ChangeNote,
    IReadOnlyList<DisclosureStatementSectionDto> Sections,
    IReadOnlyList<AdvisoryFeeRatesOfDayDto> AdvisoryFeeSchedules,
    IReadOnlyList<DisclosureStatementVersionLineDto> Versions);

/// <summary>R35: one version by its number.</summary>
public sealed record DisclosureStatementVersionDto(
    int Version, DateTimeOffset WrittenAt, string? ChangeNote, IReadOnlyList<DisclosureStatementSectionDto> Sections);

/// <summary>R6, R9: a section of a version, with no text and no version when the firm states nothing there.</summary>
public sealed record DisclosureStatementSectionDto(string Section, string Stage, string? Text, int? ChangedIn)
{
    /// <summary>R35: all seven sections in their order. No version has no text in any of them.</summary>
    internal static IReadOnlyList<DisclosureStatementSectionDto> AllOf(DisclosureStatementVersion? version) =>
        DisclosureSections.All.Select(section => Of(section, version?.SectionOf(section))).ToList();

    private static DisclosureStatementSectionDto Of(DisclosureSection section, DisclosureStatementSection? row) =>
        new(section.ToString(), DisclosureSections.StageOf(section).ToString(), row?.Text, row?.ChangedIn);
}

/// <summary>R35: a line of the list of versions. <paramref name="MaterialChanges"/> names the sections that the version changed
/// materially.</summary>
public sealed record DisclosureStatementVersionLineDto(
    int Version, DateTimeOffset WrittenAt, IReadOnlyList<string> MaterialChanges, string? ChangeNote);

/// <summary>R12: the advisory fee schedule of one currency that applies on a day.</summary>
public sealed record AdvisoryFeeRatesOfDayDto(string Currency, DateOnly EffectiveFrom, IReadOnlyList<FeeBandDto> Bands);
