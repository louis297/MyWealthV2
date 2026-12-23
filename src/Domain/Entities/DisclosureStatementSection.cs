using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-disclosure R6, R9: a section of a version that has a text.</summary>
public class DisclosureStatementSection : BaseEntity
{
    private DisclosureStatementSection()
    {
    }

    public int TenantId { get; private set; }

    public int VersionId { get; private set; }

    public DisclosureSection Section { get; private set; }

    public string Text { get; private set; } = null!;

    /// <summary>R9: the number of the version that last changed the section materially, as the person who wrote it said.</summary>
    public int ChangedIn { get; private set; }

    internal static DisclosureStatementSection Create(int tenantId, DisclosureSection section, string text, int changedIn) => new()
    {
        TenantId = tenantId, Section = section, Text = text, ChangedIn = changedIn
    };
}
