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

/// <summary>Fund-tax-statements R12: the Customer of an Account as a document and a file name them.</summary>
public sealed record UnitHolderParticulars(
    string Name, DateOnly? DateOfBirth, IReadOnlyList<string> AddressLines, string? Country, string Email, IrdNumber? IrdNumber,
    IReadOnlyList<UnitHolderParticular> Missing)
{
    public static UnitHolderParticulars From(string customerName, string email, PartyParticulars? approved, IrdNumber? irdNumber) =>
        new(string.Empty, null, [], null, string.Empty, null, []);
}
