using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The account at a custodian in which a firm holds, together, the securities quoted in one currency of all its
/// Custodial accounts (docs/features/in-kind-transfers.md R3–R5). The details and the custodian connection never
/// change; only disable and enable. One active per Tenant and currency is held by Application and an index. A row with a
/// managed fund is a fund safekeeping account instead (docs/features/managed-funds.md R18).
/// </summary>
public class SafekeepingAccount : BaseAuditableEntity
{
    public const int CustodianNameMaxLength = 100;
    public const int AccountNameMaxLength = 140;
    public const int AccountNumberMaxLength = ClientMoneyAccount.AccountNumberMaxLength;

    private SafekeepingAccount()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Managed-funds R18: the managed fund the row holds the assets of, which makes it a fund safekeeping account; null on
    /// the Tenant's own. Set when the row is created and never changed.</summary>
    public int? ManagedFundId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string CustodianName { get; private set; } = string.Empty;

    public string AccountName { get; private set; } = string.Empty;

    public string AccountNumber { get; private set; } = string.Empty;

    /// <summary>The configured custodian connection its feed is read through and its transfers are sent on (R2, R3).</summary>
    public string CustodianConnection { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static SafekeepingAccount Create(
        int tenantId,
        Currency currency,
        string custodianName,
        string accountName,
        string accountNumber,
        string custodianConnection,
        Guid? publicId = null,
        int? managedFundId = null)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Currency is required.");
        }

        if (!currency.IsActive)
        {
            throw new DomainException("Currency must be enabled.");
        }

        if (!BankConnectionName.IsValid(custodianConnection))
        {
            throw new DomainException(
                $"Custodian connection must be 1 to {BankConnectionName.MaxLength} characters: a lower-case letter, then lower-case letters, digits and hyphens.");
        }

        if (!ClientMoneyAccount.IsValidAccountNumber(accountNumber))
        {
            throw new DomainException(
                $"Account number must be 1 to {AccountNumberMaxLength} letters, digits, spaces and hyphens, with no two spaces in a row.");
        }

        return new SafekeepingAccount
        {
            TenantId = tenantId,
            Currency = currency.Code.ToUpperInvariant(),
            CustodianName = Text(custodianName, CustodianNameMaxLength, "Custodian name"),
            AccountName = Text(accountName, AccountNameMaxLength, "Account name"),
            AccountNumber = accountNumber.Trim(),
            CustodianConnection = custodianConnection,
            ManagedFundId = managedFundId,
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true
        };
    }

    public void Disable() => IsActive = false;

    public void Enable() => IsActive = true;

    private static string Text(string value, int maxLength, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length < 1 || trimmed.Length > maxLength)
        {
            throw new DomainException($"{label} must be 1 to {maxLength} characters.");
        }

        return trimmed;
    }
}
