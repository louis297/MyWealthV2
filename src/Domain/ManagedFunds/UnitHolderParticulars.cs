using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R12: what a certificate needs of a unit holder, in the order a read lists what is missing.</summary>
public enum UnitHolderParticular
{
    IrdNumber = 0,
    Address = 1,
    DateOfBirth = 2
}

/// <summary>
/// The Customer of an Account as a document and a file of a managed fund name them (docs/features/fund-tax-statements.md R12): from
/// the approved submission of their due diligence record, as it is when it is read. Stored nowhere.
/// </summary>
public sealed record UnitHolderParticulars
{
    private UnitHolderParticulars()
    {
    }

    public required string Name { get; init; }

    /// <summary>None for a company or a trust.</summary>
    public required DateOnly? DateOfBirth { get; init; }

    public required IReadOnlyList<string> AddressLines { get; init; }

    public required string? Country { get; init; }

    public required string Email { get; init; }

    public required IrdNumber? IrdNumber { get; init; }

    /// <summary>What a certificate would lack.</summary>
    public required IReadOnlyList<UnitHolderParticular> Missing { get; init; }

    /// <summary>R12: from what the Customer party has in the approved submission, <paramref name="approved"/>; with none, or with no
    /// name there, the Customer is named as <paramref name="customerName"/>. <paramref name="irdNumber"/> is the stored one.</summary>
    public static UnitHolderParticulars From(string customerName, string email, PartyParticulars? approved, IrdNumber? irdNumber)
    {
        var (person, entity) = (approved?.Person, approved?.Entity);
        var name = entity is null
            ? string.Join(' ', new[] { person?.FirstName, person?.MiddleNames, person?.FamilyName }.Where(part => part is not null))
            : entity.LegalName;
        var address = entity is null ? person?.Address : entity.Address;
        List<UnitHolderParticular> missing = [];
        if (irdNumber is null)
        {
            missing.Add(UnitHolderParticular.IrdNumber);
        }

        if (address is null)
        {
            missing.Add(UnitHolderParticular.Address);
        }

        if (entity is null && person?.DateOfBirth is null)
        {
            missing.Add(UnitHolderParticular.DateOfBirth);
        }

        return new UnitHolderParticulars
        {
            Name = string.IsNullOrEmpty(name) ? customerName : name,
            DateOfBirth = person?.DateOfBirth,
            AddressLines = address?.Lines ?? [],
            Country = address?.Country,
            Email = email,
            IrdNumber = irdNumber,
            Missing = missing
        };
    }
}
