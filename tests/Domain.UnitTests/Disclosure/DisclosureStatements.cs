using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Disclosure statements for the tests of advice-disclosure.</summary>
internal static class DisclosureStatements
{
    public const int TenantId = 7;

    /// <summary>The six sections of advice-disclosure §1.1. The firm states no reliability event.</summary>
    public static readonly DisclosureSection[] Six =
    [
        DisclosureSection.Products, DisclosureSection.Limits, DisclosureSection.Fees, DisclosureSection.Conflicts,
        DisclosureSection.Complaints, DisclosureSection.Duties
    ];

    public static DisclosureSectionEntry Text(DisclosureSection section, string? text = "A text.") => new(section, text);

    public static DisclosureStatementContent Of(
        IEnumerable<DisclosureSection> sections, IEnumerable<DisclosureSection>? changed = null, string text = "A text.") =>
        new(sections.Select(section => Text(section, text)).ToList(),
            (changed ?? []).Select(section => (DisclosureSection?)section).ToList(), null);

    public static DisclosureStatementVersion Write(
        DisclosureStatementVersion? previous, IEnumerable<DisclosureSection> sections, params DisclosureSection[] changed) =>
        DisclosureStatementVersion.Write(TenantId, Of(sections, changed), previous);

    public static (DisclosureSection, int)[] ChangedIn(this DisclosureStatementVersion version) =>
        version.SectionsInOrder().Select(row => (row.Section, row.ChangedIn)).ToArray();

    /// <summary>A person of the Tenant, a Customer with an Adviser.</summary>
    public static User Person(UserRole role, int id)
    {
        var person = User.Create(
            role, "Alex Adviser", $"person-{id}@firm.example", $"identity-{id}", TenantId, role == UserRole.Customer ? 21 : null);
        person.Id = id;
        return person;
    }
}
