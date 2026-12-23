using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-disclosure R5: one version of the disclosure statement of a Tenant, a whole document with a text or none for each of
/// the seven sections. Never changed once created: a change is a new version. No domain event (R42).
/// </summary>
public class DisclosureStatementVersion : BaseAuditableEntity
{
    private readonly List<DisclosureStatementSection> _sections = [];

    private DisclosureStatementVersion()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>From 1. A Tenant for which none was written has version 0, which is no row.</summary>
    public int Number { get; private set; }

    /// <summary>R8: what this version changes, in words that could be said to a Customer.</summary>
    public string? ChangeNote { get; private set; }

    /// <summary>The stored rows, in no order; a read takes <see cref="SectionsInOrder"/>.</summary>
    public IReadOnlyList<DisclosureStatementSection> Sections => _sections;

    /// <summary>When the version was written, which the audit columns hold.</summary>
    public DateTimeOffset WrittenAt => Created;

    /// <summary>R8, R9: the version after <paramref name="previous"/>, or version 1. Content that cannot be stored throws a
    /// <see cref="DomainException"/>.</summary>
    public static DisclosureStatementVersion Write(
        int tenantId, DisclosureStatementContent content, DisclosureStatementVersion? previous)
    {
        if (content.Refusals() is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        if (previous is not null && previous.TenantId != tenantId)
        {
            throw new DomainException("The version before is of another Tenant.");
        }

        var version = new DisclosureStatementVersion
        {
            TenantId = tenantId,
            Number = (previous?.Number ?? 0) + 1,
            ChangeNote = DisclosureStatementContent.Normalise(content.ChangeNote)
        };
        foreach (var section in DisclosureSections.All)
        {
            if (content.TextOf(section) is { } text)
            {
                var before = content.MaterialChanges!.Contains(section) ? null : previous?.SectionOf(section);
                version._sections.Add(DisclosureStatementSection.Create(tenantId, section, text, before?.ChangedIn ?? version.Number));
            }
        }

        return version;
    }

    /// <summary>The sections that have a text, in the order of R6.</summary>
    public IReadOnlyList<DisclosureStatementSection> SectionsInOrder() => _sections.OrderBy(row => row.Section).ToList();

    /// <summary>The section when it has a text, or null.</summary>
    public DisclosureStatementSection? SectionOf(DisclosureSection section) => _sections.SingleOrDefault(row => row.Section == section);

    /// <summary>R35: the sections that this version changed materially, in the order of R6.</summary>
    public IReadOnlyList<DisclosureSection> MaterialChanges() =>
        SectionsInOrder().Where(row => row.ChangedIn == Number).Select(row => row.Section).ToList();
}
