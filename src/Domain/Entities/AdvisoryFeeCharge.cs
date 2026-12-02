namespace MyWealthV2.Domain.Entities;

/// <summary>
/// What one Custodial account owes for the advisory fee of the billing periods that are accrued in full and were not
/// billed before (advisory-fee-collection R4, R5): the sum of those accrual rows, rounded to the currency's decimals,
/// written once with its period, its days and their average value. What was collected and what was waived only rise;
/// the rest is its unpaid part.
/// </summary>
public class AdvisoryFeeCharge : BaseAuditableEntity
{
    private AdvisoryFeeCharge()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int AccountId { get; private set; }

    public int AdvisoryFeeRunId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public DateOnly PeriodFrom { get; private set; }

    public DateOnly PeriodTo { get; private set; }

    public int Days { get; private set; }

    public decimal AverageValue { get; private set; }

    public decimal AccruedAmount { get; private set; }

    public decimal Amount { get; private set; }

    public decimal CollectedAmount { get; private set; }

    public decimal WaivedAmount { get; private set; }

    public int? WaivedByUserId { get; private set; }

    public DateTimeOffset? WaivedAt { get; private set; }

    public string? WaiveNote { get; private set; }

    public DateTimeOffset ChargedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>R5: what is neither collected nor waived; never below 0.</summary>
    public decimal Unpaid => Amount - CollectedAmount - WaivedAmount;

    /// <summary>R4, R5: the charge of <paramref name="rows"/>, the accrual rows of <paramref name="account"/> that are
    /// billed together, for the run <paramref name="runId"/>. None when there is no row or the amount rounds to 0. The
    /// only way to build one.</summary>
    public static AdvisoryFeeCharge? Bill(
        Account account, IReadOnlyList<AdvisoryFeeAccrual> rows, int runId, int decimalPlaces, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(rows);
        if (account.CustodyMode != CustodyMode.Custodial)
        {
            throw new DomainException("Only a Custodial account is charged an advisory fee.");
        }

        if (rows.Any(row => row.TenantId != account.TenantId || row.AccountId != account.Id))
        {
            throw new DomainException("An advisory fee charge bills the accrual rows of its own account.");
        }

        if (rows.Any(row => row.AdvisoryFeeChargeId is not null))
        {
            throw new DomainException("An accrual row is billed once.");
        }

        if (rows.Count == 0)
        {
            return null;
        }

        var accrued = rows.Sum(row => row.Amount);
        var amount = decimal.Round(accrued, decimalPlaces, MidpointRounding.AwayFromZero);
        if (amount <= 0m)
        {
            return null;
        }

        return new AdvisoryFeeCharge
        {
            PublicId = Guid.NewGuid(),
            TenantId = account.TenantId,
            AccountId = account.Id,
            AdvisoryFeeRunId = runId,
            Currency = account.Currency,
            PeriodFrom = rows.Min(row => row.Date),
            PeriodTo = rows.Max(row => row.Date),
            Days = rows.Count,
            AverageValue = decimal.Round(rows.Sum(row => row.Value) / rows.Count, 4, MidpointRounding.AwayFromZero),
            AccruedAmount = accrued,
            Amount = amount,
            ChargedAt = at
        };
    }

    /// <summary>R9: <paramref name="amount"/> was collected by a <c>Fee</c> Transaction.</summary>
    public void Collect(decimal amount)
    {
        if (amount <= 0m || amount > Unpaid)
        {
            throw new DomainException("A collection takes more than 0 and no more than the unpaid part of the charge.");
        }

        CollectedAmount += amount;
    }

    /// <summary>R22: the message when a charge has nothing left to waive.</summary>
    public const string NothingUnpaidMessage = "This charge has nothing unpaid.";

    /// <summary>R22: a TenantAdmin gives up all that is unpaid, with a note; once.</summary>
    public void Waive(int userId, string note, DateTimeOffset at)
    {
        var trimmed = note?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > 500)
        {
            throw new DomainException("A waiver needs a note of 1 to 500 characters.");
        }

        if (WaivedByUserId is not null || Unpaid <= 0m)
        {
            throw new DomainException(NothingUnpaidMessage);
        }

        WaivedAmount = Unpaid;
        WaivedByUserId = userId;
        WaivedAt = at;
        WaiveNote = trimmed;
    }
}
