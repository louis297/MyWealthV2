import type { FundTaxYear, UnitHolderTaxSummary } from "@/features/fundTax/fundTaxApi";
import { centsText } from "@/features/fundTax/fundTaxText";

// The positions and the names of Inland Revenue's layouts for a return of a fund (fund-tax-statements §4.6 and R37). They are its names
// and not the portal's: this file is the one source that holds them, and the one place where its two short words for the fund and for
// the rate stand as a label (adviser-portal-fund-tax-statements, point 5; FI32; FT39). Every figure is a field of a read.

/** A row of a table of positions: the position, the element and the figure. */
export type PositionRow = { position: string; element: string; figure: string };

const lowerRates = {
  attributedIncome: "Taxable income/loss taxed at low and/or mid rate(s)",
  netTax: "PIE tax paid / credited at low and/or mid rate(s)",
  creditsAttributed: "Total tax credits on income at low and/or mid rate(s)",
};

/** TS5: the annual reconciliation, layout IR853. */
export const yearPositions = (year: FundTaxYear): PositionRow[] => [
  { position: "5", element: "Period end date", figure: year.periodEnd },
  { position: "6", element: "Total number of certificates", figure: String(year.certificateCount) },
  { position: "7", element: "Total income/loss", figure: centsText(year.totalIncome) },
  { position: "8", element: "Total tax credits used", figure: centsText(year.totalTaxCreditsUsed) },
  { position: "9", element: "PIE tax paid / credited", figure: centsText(year.taxPaid) },
  { position: "10", element: lowerRates.attributedIncome, figure: centsText(year.lowerRates.attributedIncome) },
  { position: "11", element: lowerRates.netTax, figure: centsText(year.lowerRates.netTax) },
  { position: "12", element: lowerRates.creditsAttributed, figure: centsText(year.lowerRates.creditsAttributed) },
  { position: "13", element: "Zero-rated exited investor taxable income/loss", figure: centsText(year.zeroRatedIncome) },
  { position: "14", element: "Total zero-rated attributed foreign tax credits", figure: centsText(year.zeroRatedForeignTaxCredits) },
  { position: "16", element: "Total zero-rated attributed IC tax credits", figure: centsText(year.zeroRatedImputationCredits) },
  { position: "18", element: "Zero-rated exited investor's tax payment for exit period", figure: centsText(year.exitedInvestorsTaxPayment) },
];

export const yearPositionsOfNothing =
  "Positions 15 and 17 are 0.00 in every file: the platform holds no other tax credit and no RWT credit of a fund.";

/** TS9: the figures of a line of a certificate, layout IR854, each under the name of its position. */
export function certificateFigures(summary: UnitHolderTaxSummary): [string, string][] {
  const atLowerRates = (amount: number | undefined) => (amount === undefined ? "None: taxed at one rate, or not at all" : centsText(amount));
  return [
    ["Total income/loss", centsText(summary.attributedIncome)],
    ["Total tax credits used", centsText(summary.creditsUsed)],
    ["PIE tax paid / credited", centsText(summary.netTax)],
    [lowerRates.attributedIncome, atLowerRates(summary.lowerRates?.attributedIncome)],
    [lowerRates.netTax, atLowerRates(summary.lowerRates?.netTax)],
    [lowerRates.creditsAttributed, atLowerRates(summary.lowerRates?.creditsAttributed)],
    ["Zero-rated and exited investor taxable income/loss", centsText(summary.zeroRatedIncome)],
    ["Total zero-rated attributed foreign tax credits", centsText(summary.zeroRatedForeignTaxCredits)],
    ["Total zero-rated attributed IC tax credits", centsText(summary.zeroRatedImputationCredits)],
    ["Zero-rated exited investor's tax payment for exit period", centsText(summary.exitPayment)],
  ];
}
