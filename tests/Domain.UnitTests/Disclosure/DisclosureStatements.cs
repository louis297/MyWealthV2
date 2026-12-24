using MyWealthV2.Domain.AdviceRecords;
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

    public static DateTimeOffset At(DateOnly day) => new(day.ToDateTime(new TimeOnly(3, 0)), TimeSpan.Zero);

    /// <summary>The version as it was written on <paramref name="day"/>.</summary>
    public static DisclosureStatementVersion On(DisclosureStatementVersion version, DateOnly day) => WrittenAt(version, At(day));

    /// <summary>The version as it was written at <paramref name="at"/>.</summary>
    public static DisclosureStatementVersion WrittenAt(DisclosureStatementVersion version, DateTimeOffset at)
    {
        version.Created = at;
        return version;
    }

    /// <summary>A version of what the firm states about an Adviser.</summary>
    public static AdviserStatementVersion Adviser(
        int id, AdviserStatementVersion? previous, DateOnly day, bool material = true) => Adviser(id, previous, At(day), material);

    /// <summary>The same, written at <paramref name="at"/>.</summary>
    public static AdviserStatementVersion Adviser(
        int id, AdviserStatementVersion? previous, DateTimeOffset at, bool material = true) =>
        AdviserStatementVersion.Write(
            Person(UserRole.Adviser, id), new AdviserStatementContent(true, null, material), previous,
            new AdvicePerson(3, "Tess Admin"), at);

    /// <summary>A line in force of a Customer, given and recorded on <paramref name="day"/>.</summary>
    public static DisclosureLine Line(
        DisclosureStatementVersion? statement, IEnumerable<DisclosureSection> sections, AdviserStatementVersion? adviser = null,
        DateOnly? day = null)
    {
        var given = day ?? new DateOnly(2027, 6, 1);
        var content = new DisclosureLineContent
        {
            GivenOn = given,
            Channel = AdviceChannel.Email,
            InWriting = true,
            StatementVersion = statement?.Number,
            Sections = sections.Select(section => (DisclosureSection?)section).ToList(),
            NamesAdviser = adviser is not null,
            AdviserVersion = adviser?.Number
        };
        return DisclosureLine.Record(
            Person(UserRole.Customer, 31), content, statement, adviser, adviser is null ? null : "Alex Adviser",
            new AdvicePerson(21, "Alex Adviser"), At(given));
    }
}
