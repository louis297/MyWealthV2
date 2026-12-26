namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-managed-funds: the wording of a managed fund, its accounts and its counts in a valuation run.</summary>
public static class ManagedFundText
{
    public const string NoFund = "This firm has no managed fund. A TenantAdmin opens one in the Adviser Portal.";

    /// <summary>BO-F6: over the firm bank accounts.</summary>
    public const string FirmBankAccounts =
        "The firm's own bank account. A managed fund of this firm pays its management fee and its expenses into it. The platform does not read it and sends nothing from it.";

    /// <summary>BO-F1: the last day with a stored fund valuation, or "Not valued yet".</summary>
    public static string ValuedThrough(ManagedFundItem fund) =>
        fund.ValuedThrough is { } day ? LedgerText.Date(day) : "Not valued yet";

    /// <summary>BO-F1, BO-F2: "Unit price held: 2027-05-17", or null for a fund with no held price.</summary>
    public static string? Held(ManagedFundItem fund) =>
        fund.Unit?.HeldDate is { } day ? $"Unit price held: {LedgerText.Date(day)}" : null;
}
