using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Infrastructure.Data;

/// <summary>
/// The demo tenant and its demo catalog (demo-tenant-seed §5.1, R13). Shared by the demo seed
/// and the Development seeders, so both write the same tenant code, name, instruments and grants.
/// </summary>
public static class DemoCatalog
{
    public const string TenantCode = "demo";

    public const string TenantName = "Demo Advisory";

    public const string CustomerTransactionsReportCode = "customer-transactions";

    public const string AdviserBalancesReportCode = "adviser-balances";

    public const string BankReconciliationReportCode = "bank-reconciliation";

    public const string CustomerFifReportCode = "customer-fif";

    public const string CustomerIncomeSummaryReportCode = "customer-income-summary";

    public const string CustomerPerformanceReportCode = "customer-performance";

    public const string CustomerStatementReportCode = "customer-statement";

    public const string CustomerTradeConfirmationReportCode = "customer-trade-confirmation";

    public const string FundsUnderManagementReportCode = "funds-under-management";

    public const string FeeIncomeReportCode = "fee-income";

    public const string CustodianReconciliationReportCode = "custodian-reconciliation";

    /// <summary>Due-diligence-file-and-register R32, R52: the twelfth catalog report.</summary>
    public const string DueDiligenceRegisterReportCode = "due-diligence-register";

    /// <summary>Advice-document R1, R38: the thirteenth catalog report.</summary>
    public const string CustomerAdviceDocumentReportCode = "customer-advice-document";

    /// <summary>Fund-dealing R37: the fourteenth catalog report.</summary>
    public const string CustomerUnitConfirmationReportCode = "customer-unit-confirmation";

    /// <summary>Fund-pricing-errors R37: the fifteenth catalog report.</summary>
    public const string CustomerPricingErrorNoticeReportCode = "customer-pricing-error-notice";

    /// <summary>Fund-pricing-errors R39: the sixteenth catalog report.</summary>
    public const string PricingErrorReportCode = "pricing-error-report";

    /// <summary>Fund-tax-statements R15: the seventeenth catalog report.</summary>
    public const string CustomerFundTaxStatementReportCode = "customer-fund-tax-statement";

    /// <summary>Fund-tax-statements R23: the eighteenth catalog report.</summary>
    public const string CustomerFundExitNoticeReportCode = "customer-fund-exit-notice";

    /// <summary>Fund-tax-statements R40: the nineteenth catalog report.</summary>
    public const string FundTaxReturnReportCode = "fund-tax-return-report";

    /// <summary>Fund-update R31: the twentieth catalog report.</summary>
    public const string FundUpdateReportCode = "fund-update";

    /// <summary>Fund-limits R26: the twenty-first catalog report.</summary>
    public const string LimitBreachReportCode = "limit-breach-report";

    public static IReadOnlyList<string> ReportCodes { get; } =
        [CustomerTransactionsReportCode, AdviserBalancesReportCode, BankReconciliationReportCode, CustomerFifReportCode, CustomerIncomeSummaryReportCode,
            CustomerPerformanceReportCode, CustomerStatementReportCode, CustomerTradeConfirmationReportCode, FundsUnderManagementReportCode,
            FeeIncomeReportCode, CustodianReconciliationReportCode, DueDiligenceRegisterReportCode,
            CustomerAdviceDocumentReportCode, CustomerUnitConfirmationReportCode, CustomerPricingErrorNoticeReportCode, PricingErrorReportCode,
            CustomerFundTaxStatementReportCode, CustomerFundExitNoticeReportCode, FundTaxReturnReportCode, FundUpdateReportCode,
            LimitBreachReportCode];

    /// <summary>Customer-statement R37: the firm details of the demo tenant. No name, so the Tenant's name is printed.</summary>
    public static FirmDetails FirmDetails { get; } = FirmDetails.Create(
        null,
        "1 Example Street\nWellington 6011\nNew Zealand",
        "Questions about this document: statements@demo.example",
        "Demo firm. Not a real provider.");

    /// <summary>
    /// Customer-statement R37: sets the demo firm details on <paramref name="tenant"/> when none of the four is set, and
    /// says whether it did. Details a person has set are left as they are.
    /// </summary>
    public static bool EnsureFirmDetails(Tenant tenant)
    {
        if (!tenant.FirmDetails.IsEmpty)
        {
            return false;
        }

        tenant.SetFirmDetails(FirmDetails);
        return true;
    }

    /// <summary>Demo-catalog-tax-years R1, R3: the first of the two tax years of the rows the seeds write.</summary>
    public const int FirstTaxYear = 2026;

    /// <summary>Demo-catalog-tax-years R1, R3: the second of the two tax years, the one the seeds wrote alone before.</summary>
    public const int TaxYear = 2027;

    /// <summary>
    /// Demo-catalog-tax-years R2: the note of the three ASX rows of tax year 2026, the year Inland Revenue's tool
    /// confirmed when a person checked it.
    /// </summary>
    public const string AsxCheckedNote =
        "Checked on 2026-11-27 in Inland Revenue's FIF Australian listed share exemption tool: exempt for 1 April 2025 to 31 March 2026.";

    /// <summary>
    /// Instrument-tax-attributes §5.1, §11 point 9: the note of the three ASX rows of tax year 2027. Inland Revenue's
    /// tool answered for tax year 2026 only when a person checked it, so the 2027 rows are an assumption.
    /// </summary>
    public const string AsxNote =
        "Assumed from tax year 2026: on 2026-11-27 Inland Revenue's FIF Australian listed share exemption tool showed the exemption for 1 April 2025 to 31 March 2026 only.";

    public static IReadOnlyList<DemoInstrument> Instruments { get; } =
    [
        new("VTI", "Vanguard Total Stock Market ETF", "USD", "US", FifTreatment.Attributing, AssetCategory.InternationalEquities, 250.00m),
        new("AAPL", "Apple Inc.", "USD", "US", FifTreatment.Attributing, AssetCategory.InternationalEquities, 180.00m),
        new("MSFT", "Microsoft Corporation", "USD", "US", FifTreatment.Attributing, AssetCategory.InternationalEquities, 400.00m),
        new("AIA", "Auckland International Airport", "NZD", "NZ", FifTreatment.NotForeign, AssetCategory.AustralasianEquities, 8.50m),
        new("FPH", "Fisher & Paykel Healthcare", "NZD", "NZ", FifTreatment.NotForeign, AssetCategory.AustralasianEquities, 30.00m),
        new("MEL", "Meridian Energy", "NZD", "NZ", FifTreatment.NotForeign, AssetCategory.AustralasianEquities, 5.50m),
        new("BHP", "BHP Group", "AUD", "AU", FifTreatment.ExemptAsxListed, AssetCategory.AustralasianEquities, 45.00m, AsxNote, AsxCheckedNote),
        new("CBA", "Commonwealth Bank of Australia", "AUD", "AU", FifTreatment.ExemptAsxListed, AssetCategory.AustralasianEquities, 130.00m, AsxNote, AsxCheckedNote),
        new("WOW", "Woolworths Group", "AUD", "AU", FifTreatment.ExemptAsxListed, AssetCategory.AustralasianEquities, 35.00m, AsxNote, AsxCheckedNote),
        new("SAP", "SAP SE", "EUR", "DE", FifTreatment.Attributing, AssetCategory.InternationalEquities, 180.00m),
        new("AIR", "Airbus SE", "EUR", "NL", FifTreatment.Attributing, AssetCategory.InternationalEquities, 150.00m),
        new("OR", "L'Oréal", "EUR", "FR", FifTreatment.Attributing, AssetCategory.InternationalEquities, 400.00m),
        new("SHEL", "Shell plc", "GBP", "GB", FifTreatment.Attributing, AssetCategory.InternationalEquities, 28.00m),
        new("HSBA", "HSBC Holdings", "GBP", "GB", FifTreatment.Attributing, AssetCategory.InternationalEquities, 7.00m),
        new("ULVR", "Unilever", "GBP", "GB", FifTreatment.Attributing, AssetCategory.InternationalEquities, 45.00m),
        new("7203", "Toyota Motor", "JPY", "JP", FifTreatment.Attributing, AssetCategory.InternationalEquities, 3000m),
        new("6758", "Sony Group", "JPY", "JP", FifTreatment.Attributing, AssetCategory.InternationalEquities, 13000m),
        new("9984", "SoftBank Group", "JPY", "JP", FifTreatment.Attributing, AssetCategory.InternationalEquities, 8000m)
    ];

    /// <summary>
    /// Demo-catalog-tax-years R4 to R8 (instrument-tax-attributes R24, R25): classifies an instrument of a seed's own
    /// list for tax years 2026 and 2027. An instrument with no tax attribute gets the issuer country and both rows (R4).
    /// One whose tax attributes are exactly what a seed wrote before, the country and one row of tax year 2027 with the
    /// treatment and the note given here, gets the row of 2026 and keeps its row of 2027 (R5). Any other is left
    /// unchanged (R6). Writes through <see cref="Instrument.SetTaxAttributes"/>; a row it adds gets
    /// <paramref name="createdBy"/> (R8).
    /// </summary>
    public static DemoClassification Classify(
        Instrument instrument,
        string issuerCountry,
        FifTreatment treatment,
        string? firstYearNote,
        string? note,
        int latestTaxYear,
        string createdBy)
    {
        if (instrument.IssuerCountry is null && instrument.FifTreatments.Count == 0)
        {
            Write(instrument, issuerCountry, treatment, firstYearNote, note, latestTaxYear, createdBy);
            return DemoClassification.Classified;
        }

        if (instrument.IssuerCountry == issuerCountry
            && instrument.FifTreatments is [{ TaxYear: TaxYear } row]
            && row.Treatment == treatment
            && row.Note == note)
        {
            Write(instrument, issuerCountry, treatment, firstYearNote, note, latestTaxYear, createdBy);
            return DemoClassification.TaxYear2026Added;
        }

        return DemoClassification.AlreadyClassified;
    }

    /// <summary>
    /// Portfolio-purpose R31: gives an instrument of a seed's own list one row of 100 in <paramref name="category"/> when it is
    /// not categorised, and says whether it did. An instrument that has a row is left unchanged.
    /// </summary>
    public static bool Categorise(Instrument instrument, AssetCategory category, string createdBy)
    {
        if (instrument.AssetCategories.Count > 0)
        {
            return false;
        }

        instrument.SetAssetCategories([new AssetCategoryInput(category, 100m)], null);
        foreach (var row in instrument.AssetCategories)
        {
            row.CreatedBy ??= createdBy;
        }

        return true;
    }

    private static void Write(
        Instrument instrument,
        string issuerCountry,
        FifTreatment treatment,
        string? firstYearNote,
        string? note,
        int latestTaxYear,
        string createdBy)
    {
        instrument.SetTaxAttributes(
            issuerCountry,
            [new FifTreatmentInput(FirstTaxYear, treatment, firstYearNote), new FifTreatmentInput(TaxYear, treatment, note)],
            latestTaxYear);
        foreach (var row in instrument.FifTreatments)
        {
            row.CreatedBy ??= createdBy;
        }
    }
}

/// <summary>Demo-catalog-tax-years R4 to R6, R11: what a seed did to one instrument of its list.</summary>
public enum DemoClassification
{
    /// <summary>R6: left unchanged.</summary>
    AlreadyClassified,

    /// <summary>R4: the issuer country and both rows written.</summary>
    Classified,

    /// <summary>R5: the row of tax year 2026 added to the row an earlier seed wrote.</summary>
    TaxYear2026Added
}

/// <summary>
/// One instrument of the demo catalog with its tax attributes for <see cref="DemoCatalog.FirstTaxYear"/> and
/// <see cref="DemoCatalog.TaxYear"/> (<paramref name="FirstYearNote"/> and <paramref name="Note"/> are the notes of the two
/// rows), its one asset category (portfolio-purpose R31, §5.1) and its opening
/// price (rich-seed-outside-development R11, §5.1): the value TestSeed writes on 2026-01-01, and the rich seed's opening
/// value of a series that is not live. Not a market price of any day.
/// </summary>
public sealed record DemoInstrument(
    string Symbol,
    string Name,
    string QuoteCurrency,
    string IssuerCountry,
    FifTreatment Treatment,
    AssetCategory Category,
    decimal OpeningPrice,
    string? Note = null,
    string? FirstYearNote = null);

/// <summary>
/// Portfolio-purpose R32, §5.1: what a seed states that one of its portfolios is for. The texts are invented. The suited
/// profiles are names of the starting risk questionnaire.
/// </summary>
public sealed record DemoPortfolioPurpose(string Description, string Objective, IReadOnlyList<string> SuitedProfiles)
{
    private const string LongTermGrowth = "Growth over ten years or more. The value can fall a long way in a bad year.";

    /// <summary>"Demo Growth" of <see cref="TestSeed"/>.</summary>
    public static DemoPortfolioPurpose DemoGrowth { get; } =
        new("One fund of United States shares.", LongTermGrowth, ["Growth", "Aggressive"]);

    /// <summary>"Global equities" of the rich seed.</summary>
    public static DemoPortfolioPurpose GlobalEquities { get; } = new(
        "A fund of United States shares and two large United States companies.", LongTermGrowth, ["Growth", "Aggressive"]);

    /// <summary>"NZ income" of the rich seed.</summary>
    public static DemoPortfolioPurpose NzIncome { get; } = new(
        "Three New Zealand companies that pay regular dividends.",
        "Dividend income in New Zealand dollars, with some growth. All of it is in shares, so the value can fall a long way.",
        ["Growth"]);

    /// <summary>The suited profiles that are on the Tenant's current list; a seed leaves the others out.</summary>
    public async Task<IReadOnlyList<string>> SuitedProfilesOfAsync(
        ApplicationDbContext db, int tenantId, CancellationToken cancellationToken)
    {
        var list = await CurrentRiskProfiles.NamesAsync(db, tenantId, cancellationToken);
        return list.Where(name => SuitedProfiles.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
    }
}
