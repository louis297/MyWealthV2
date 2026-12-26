namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-managed-funds: the wording of a managed fund, its accounts and its counts in a valuation run.</summary>
public static class ManagedFundText
{
    public const string NoFund = "This firm has no managed fund. A TenantAdmin opens one in the Adviser Portal.";

    /// <summary>BO-F2: an unknown fund, and a fund of another tenant.</summary>
    public const string NotFound = "This tenant has no such managed fund.";

    /// <summary>BO-F3: over the bank accounts of a fund.</summary>
    public const string FundBankAccounts =
        "The bank account in which the fund's custodian holds the cash of this fund. It is not the firm's client money account. The firm can open an account of the fund in a currency once this fund has an active bank account in it.";

    /// <summary>BO-F5: over the safekeeping accounts of a fund.</summary>
    public const string FundSafekeepingAccounts =
        "The account at a custodian in which the securities of this fund are held. It is not the firm's safekeeping account.";

    /// <summary>BO-F6: over the firm bank accounts.</summary>
    public const string FirmBankAccounts =
        "The firm's own bank account. A managed fund of this firm pays its management fee and its expenses into it. The platform does not read it and sends nothing from it.";

    /// <summary>BO-F7: under the firm bank accounts of a tenant whose funds have no active one to pay into.</summary>
    public const string NoFirmBankAccount =
        "This firm has a managed fund and no firm bank account. A fund charge cannot be paid until one is recorded.";

    /// <summary>BO-F7: whether the tenant has a managed fund and no active firm bank account.</summary>
    public static bool CannotPayACharge(IReadOnlyList<ManagedFundItem> funds, IReadOnlyList<FirmBankAccountItem> accounts) =>
        funds.Count > 0 && !accounts.Any(account => account.IsActive);

    /// <summary>BO-F1: the last day with a stored fund valuation, or "Not valued yet".</summary>
    public static string ValuedThrough(ManagedFundItem fund) =>
        fund.ValuedThrough is { } day ? LedgerText.Date(day) : "Not valued yet";

    /// <summary>BO-F9: one sentence for each fund with a held price, under the valuation runs.</summary>
    public static IReadOnlyList<string> WaitingForAPrice(IReadOnlyList<ManagedFundItem> funds) =>
        [
            .. from fund in funds
            where fund.Unit?.HeldDate is not null
            select $"The unit price of {fund.Name} is held for {LedgerText.Date(fund.Unit!.HeldDate!.Value)}. A TenantAdmin settles it in the Adviser Portal; "
                   + "the fund and the accounts that hold its units wait until then. A run after that deals the instructions that waited."
        ];

    /// <summary>BO-F2: the last day whose unit price is settled, or "Not priced yet".</summary>
    public static string PricedThrough(ManagedFundUnitItem unit) =>
        unit.PricedThrough is { } day ? LedgerText.Date(day) : "Not priced yet";

    /// <summary>BO-F2: the last day whose instructions are dealt, or "Not dealt yet".</summary>
    public static string DealtThrough(ManagedFundUnitItem unit) =>
        unit.DealtThrough is { } day ? LedgerText.Date(day) : "Not dealt yet";

    /// <summary>BO-F1, BO-F2: "Unit price held: 2027-05-17", or null for a fund with no held price.</summary>
    public static string? Held(ManagedFundItem fund) =>
        fund.Unit?.HeldDate is { } day ? $"Unit price held: {LedgerText.Date(day)}" : null;
}
