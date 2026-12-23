using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-disclosure R18: a section of the version that a line says was given.</summary>
public class DisclosureLineSection
{
    private DisclosureLineSection()
    {
    }

    public int LineId { get; private set; }

    public DisclosureSection Section { get; private set; }

    public int TenantId { get; private set; }

    internal static DisclosureLineSection Create(int tenantId, DisclosureSection section) =>
        new() { TenantId = tenantId, Section = section };
}
