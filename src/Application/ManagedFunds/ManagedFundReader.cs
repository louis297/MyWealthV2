using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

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

    /// <summary>Fund-charges R40: the management fee rate of <paramref name="today"/> of each fund that has one.</summary>
    public static async Task<IReadOnlyDictionary<int, ManagedFundFeeDto>> FeesAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, DateOnly today, CancellationToken cancellationToken) =>
        (await db.ManagementFeeRates.AsNoTracking()
            .Where(rate => fundIds.Contains(rate.ManagedFundId) && rate.EffectiveFrom <= today)
            .ToListAsync(cancellationToken))
        .GroupBy(rate => rate.ManagedFundId)
        .Select(rates => ManagementFeeRate.On(rates, today)!)
        .ToDictionary(rate => rate.ManagedFundId, rate => new ManagedFundFeeDto(rate.RatePercent, rate.EffectiveFrom));

    public static async Task<ManagedFundDetailDto> DetailAsync(
        IApplicationDbContext db, ManagedFund fund, Guid tenantPublicId, DateOnly today, CancellationToken cancellationToken)
    {
        var accounts = await AccountsAsync(db, [fund.Id], cancellationToken);
        var units = await UnitPriceReader.UnitsAsync(db, [fund], cancellationToken);
        var pieDays = (await FundTaxSettingsReader.PieDaysAsync(db, [fund.Id], cancellationToken)).GetValueOrDefault(fund.Id);
        var breaches = (await FundLimitReader.CountsAsync(db, [fund.Id], cancellationToken)).GetValueOrDefault(fund.Id);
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
            ManagementFee = (await FeesAsync(db, [fund.Id], today, cancellationToken)).GetValueOrDefault(fund.Id),
            OpenFundChargePayments = (await FundChargePaymentReader.OpenCountsAsync(db, [fund.Id], cancellationToken)).GetValueOrDefault(fund.Id),
            MultiRatePieFrom = pieDays?.From,
            MultiRatePieTo = pieDays?.To,
            IncomeThrough = fund.IncomeThrough,
            AttributedThrough = fund.AttributedThrough,
            OpenFundTaxQuarters = (await FundTaxQuarterReader.OpenCountsAsync(db, [fund.Id], cancellationToken)).GetValueOrDefault(fund.Id),
            TargetInvestmentMix = (await FundTargetInvestmentMixReader.OfFundsAsync(db, [fund.Id], today, cancellationToken)).GetValueOrDefault(fund.Id),
            LatestFundUpdate = (await FundUpdateReleaseReader.LatestAsync(db, [fund.Id], cancellationToken)).TryGetValue(fund.Id, out var released) ? released : null,
            LimitsCheckedThrough = fund.LimitsCheckedThrough,
            OpenLimitBreaches = breaches.Open,
            UnassessedLimitBreaches = breaches.Unassessed,
            PieRequirements = await PieQuarterEndReader.LatestAsync(db, fund, cancellationToken),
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
        ManagedFund fund, Guid tenantPublicId, IEnumerable<ManagedFundAccountDto> accounts, ManagedFundUnitDto? unit, ManagedFundFeeDto? fee,
        int openFundChargePayments, FundPieDays? pieDays, int openFundTaxQuarters,
        IReadOnlyList<TargetInvestmentMixRowDto>? targetInvestmentMix, DateOnly? latestFundUpdate, FundLimitBreachCounts breaches) => new()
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
        ManagementFee = fee,
        OpenFundChargePayments = openFundChargePayments,
        MultiRatePieFrom = pieDays?.From,
        MultiRatePieTo = pieDays?.To,
        IncomeThrough = fund.IncomeThrough,
        AttributedThrough = fund.AttributedThrough,
        OpenFundTaxQuarters = openFundTaxQuarters,
        TargetInvestmentMix = targetInvestmentMix,
        LatestFundUpdate = latestFundUpdate,
        LimitsCheckedThrough = fund.LimitsCheckedThrough,
        OpenLimitBreaches = breaches.Open,
        UnassessedLimitBreaches = breaches.Unassessed,
        Accounts = [.. accounts],
        RowVersion = Convert.ToBase64String(fund.RowVersion ?? [])
    };
}
