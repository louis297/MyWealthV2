using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R8: the stored particulars of one party of the kind <c>Person</c> in one submission, keyed by
/// the two. <see cref="Person"/> is the value they hold.
/// </summary>
public class DueDiligencePersonParticulars
{
    private DueDiligencePersonParticulars()
    {
    }

    public int SubmissionId { get; private set; }

    public int PartyId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The party these particulars are of.</summary>
    public DueDiligenceParty Party { get; private set; } = null!;

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string? FamilyName { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? AddressLine1 { get; private set; }

    public string? AddressLine2 { get; private set; }

    public string? AddressLine3 { get; private set; }

    public string? AddressLine4 { get; private set; }

    public string? AddressCountry { get; private set; }

    /// <summary>The particulars as the value of §4.3.</summary>
    public PersonParticulars Person => PersonParticulars.FromStored(
        FirstName,
        MiddleNames,
        FamilyName,
        DateOfBirth,
        AddressCountry is null
            ? null
            : Address.FromStored(
                new[] { AddressLine1, AddressLine2, AddressLine3, AddressLine4 }.OfType<string>().ToArray(),
                AddressCountry));

    internal static DueDiligencePersonParticulars Create(int tenantId, DueDiligenceParty party) =>
        new() { TenantId = tenantId, Party = party };

    internal void Set(PersonParticulars person)
    {
        FirstName = person.FirstName;
        MiddleNames = person.MiddleNames;
        FamilyName = person.FamilyName;
        DateOfBirth = person.DateOfBirth;
        var lines = person.Address?.Lines ?? [];
        AddressLine1 = lines.ElementAtOrDefault(0);
        AddressLine2 = lines.ElementAtOrDefault(1);
        AddressLine3 = lines.ElementAtOrDefault(2);
        AddressLine4 = lines.ElementAtOrDefault(3);
        AddressCountry = person.Address?.Country;
    }
}
