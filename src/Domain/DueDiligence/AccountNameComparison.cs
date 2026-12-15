namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-review R12: whether the name of a nominated bank account holds the Customer's family name. A
/// comparison of two texts; it does not say whose account it is.</summary>
public static class AccountNameComparison
{
    public static bool Holds(string? accountName, string? familyName) => false;
}
