using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The bank account of the firm itself in one currency, into which its managed funds pay their fund charges
/// (docs/features/fund-charges.md R22). Its four details have the shapes of a client money account and never change; only
/// disable and enable. It has no bank connection and is in no custody pool: the platform does not read it.
/// </summary>
public class FirmBankAccount : BaseAuditableEntity
{
    private FirmBankAccount()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string BankName { get; private set; } = string.Empty;

    public string AccountName { get; private set; } = string.Empty;

    public string AccountNumber { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static FirmBankAccount Create(
        int tenantId, Currency currency, string bankName, string accountName, string accountNumber, Guid? publicId = null)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Currency is required.");
        }

        if (!currency.IsActive)
        {
            throw new DomainException("Currency must be enabled.");
        }

        return new FirmBankAccount
        {
            TenantId = tenantId,
            Currency = currency.Code.ToUpperInvariant(),
            BankName = ClientMoneyAccount.NormaliseText(bankName, ClientMoneyAccount.BankNameMaxLength, "Bank name"),
            AccountName = ClientMoneyAccount.NormaliseText(accountName, ClientMoneyAccount.AccountNameMaxLength, "Account name"),
            AccountNumber = ClientMoneyAccount.NormaliseAccountNumber(accountNumber),
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true
        };
    }

    public void Disable() => IsActive = false;

    public void Enable() => IsActive = true;
}
