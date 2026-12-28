namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R49, §8.1: the tax of a unit holder for a tax year, in one fund and one Account. <c>LowerRates</c> is
/// <c>null</c> when the fund taxed them at one rate or not at all.</summary>
public record UnitHolderTaxSummaryDto(
    Guid ManagedFundId,
    string ManagedFundName,
    string Symbol,
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    int TaxYear,
    string CertificateReference,
    DateOnly Through,
    bool Final,
    decimal AttributedIncome,
    decimal GrossTax,
    decimal ForeignTaxCreditsUsed,
    decimal ImputationCreditsUsed,
    decimal CreditsUsed,
    decimal NetTax,
    decimal ForeignTaxCreditsNotUsed,
    decimal ZeroRatedIncome,
    decimal ZeroRatedForeignTaxCredits,
    decimal ZeroRatedImputationCredits,
    decimal ExitPayment,
    decimal UnitsCancelled,
    decimal UnitsIssued,
    decimal RateAtYearEnd,
    bool RateChanged,
    IReadOnlyList<TaxAtRateDto> ByRate,
    TaxAtLowerRatesDto? LowerRates);

/// <summary>Fund-tax-statements R11: what was taxed at one rate.</summary>
public sealed record TaxAtRateDto(decimal RatePercent, decimal AttributedIncome, decimal GrossTax, decimal CreditsUsed, decimal NetTax);

/// <summary>Fund-tax-statements R11: what was taxed below the highest rate, with the credits attributed, used or not.</summary>
public sealed record TaxAtLowerRatesDto(decimal AttributedIncome, decimal NetTax, decimal CreditsAttributed);

/// <summary>Fund-tax-statements R49: a tax summary as the Account reads it, with its tax lines, oldest first.</summary>
public sealed record AccountFundTaxSummaryDto : UnitHolderTaxSummaryDto
{
    public AccountFundTaxSummaryDto(UnitHolderTaxSummaryDto summary) : base(summary)
    {
    }

    public required IReadOnlyList<AccountFundTaxLineDto> Lines { get; init; }
}

/// <summary>Fund-tax-statements R47: a tax summary in the tax year of a fund, with its holder.</summary>
public sealed record FundTaxYearUnitHolderDto : UnitHolderTaxSummaryDto
{
    public FundTaxYearUnitHolderDto(UnitHolderTaxSummaryDto summary) : base(summary)
    {
    }

    public required UnitHolderDto Holder { get; init; }
}

/// <summary>Fund-tax-statements R12: a unit holder as a document and a file name them, but for the IRD number, which is masked.
/// <c>Missing</c> is what a certificate would lack.</summary>
public sealed record UnitHolderDto(
    string Name, string? IrdNumber, DateOnly? DateOfBirth, IReadOnlyList<string> Address, string? Country, string Email, IReadOnlyList<string> Missing);

/// <summary>Fund-tax-statements R47: a tax year of a fund in the list, with the figures of its applied quarters.</summary>
public sealed record FundTaxYearSummaryDto(
    int TaxYear,
    DateOnly From,
    DateOnly To,
    DateOnly? Through,
    bool Final,
    bool Complete,
    int CertificateCount,
    decimal TotalIncome,
    decimal TaxPaid,
    int HoldersWithoutIrdNumber);

/// <summary>Fund-tax-statements R30, R32, R47, §8.1: a tax year of a fund, under the names of Inland Revenue's annual
/// reconciliation.</summary>
public sealed record FundTaxYearDto(
    Guid ManagedFundId,
    string? FundIrdNumber,
    int TaxYear,
    DateOnly From,
    DateOnly To,
    DateOnly PeriodEnd,
    DateOnly? Through,
    bool Final,
    bool Complete,
    string Currency,
    DateOnly InformationDueOn,
    DateOnly StatementsDueOn,
    IReadOnlyList<FundTaxYearQuarterDto> Quarters,
    int CertificateCount,
    int HoldersWithoutIrdNumber,
    decimal TotalIncome,
    decimal TotalTaxCreditsUsed,
    decimal TaxPaid,
    TaxAtLowerRatesDto LowerRates,
    decimal ZeroRatedIncome,
    decimal ZeroRatedForeignTaxCredits,
    decimal ZeroRatedImputationCredits,
    decimal ExitedInvestorsTaxPayment);

public sealed record FundTaxYearQuarterDto(Guid Id, int Quarter, DateOnly From, DateOnly To, string Status);
