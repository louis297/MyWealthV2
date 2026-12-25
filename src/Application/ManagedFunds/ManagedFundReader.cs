using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R8: what a fund item shows of the rows that belong to the fund.</summary>
internal static class ManagedFundReader
{
    /// <summary>The fund accounts of each fund, sorted by currency.</summary>
    public static async Task<ILookup<int, ManagedFundAccountDto>> AccountsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        (await db.Accounts.AsNoTracking()
            .Where(account => account.ManagedFundId != null && fundIds.Contains(account.ManagedFundId.Value))
            .OrderBy(account => account.Currency)
            .ToListAsync(cancellationToken))
        .ToLookup(
            account => account.ManagedFundId!.Value,
            account => new ManagedFundAccountDto(account.PublicId, account.Currency.Trim(), account.Name, account.Status.ToString()));

    public static async Task<ManagedFundDetailDto> DetailAsync(
        IApplicationDbContext db, ManagedFund fund, Guid tenantPublicId, CancellationToken cancellationToken)
    {
        var accounts = await AccountsAsync(db, [fund.Id], cancellationToken);
        var units = await UnitPriceReader.UnitsAsync(db, [fund], cancellationToken);
        var bankAccounts = await db.ClientMoneyAccounts.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id)
            .OrderBy(row => row.Currency).ThenByDescending(row => row.IsActive).ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var safekeepingAccounts = await db.SafekeepingAccounts.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id)
            .OrderBy(row => row.Currency).ThenByDescending(row => row.IsActive).ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        return new ManagedFundDetailDto
        {
            Id = fund.PublicId,
            TenantId = tenantPublicId,
            Name = fund.Name,
            BaseCurrency = fund.BaseCurrency.Trim(),
            StartDate = fund.StartDate,
            SupervisorName = fund.SupervisorName,
            CustodianName = fund.CustodianName,
            Status = fund.Status.ToString(),
            IsActive = fund.IsActive,
            ValuedThrough = fund.ValuedThrough,
            Unit = units.GetValueOrDefault(fund.Id),
            Accounts = [.. accounts[fund.Id]],
            BankAccounts =
            [
                .. bankAccounts.Select(row => new ManagedFundBankAccountDto(
                    row.PublicId, row.Currency.Trim(), row.BankName, row.AccountName, row.AccountNumber, row.IsActive))
            ],
            SafekeepingAccounts =
            [
                .. safekeepingAccounts.Select(row => new ManagedFundSafekeepingAccountDto(
                    row.PublicId, row.Currency.Trim(), row.CustodianName, row.AccountName, row.AccountNumber, row.IsActive))
            ],
            RowVersion = Convert.ToBase64String(fund.RowVersion ?? [])
        };
    }

    public static ManagedFundDto Item(
        ManagedFund fund, Guid tenantPublicId, IEnumerable<ManagedFundAccountDto> accounts, ManagedFundUnitDto? unit) => new()
    {
        Id = fund.PublicId,
        TenantId = tenantPublicId,
        Name = fund.Name,
        BaseCurrency = fund.BaseCurrency.Trim(),
        StartDate = fund.StartDate,
        SupervisorName = fund.SupervisorName,
        CustodianName = fund.CustodianName,
        Status = fund.Status.ToString(),
        IsActive = fund.IsActive,
        ValuedThrough = fund.ValuedThrough,
        Unit = unit,
        Accounts = [.. accounts],
        RowVersion = Convert.ToBase64String(fund.RowVersion ?? [])
    };
}
