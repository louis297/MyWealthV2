/** adviser-portal-managed-funds "Dates, amounts and words": the words of the kind of a line of a fund valuation, which a line of a
 * price check has too (adviser-portal-fund-pricing-errors). */
export const valuationKindWords: Record<string, string> = {
  Account: "Account",
  DividendReceivable: "Dividend not yet paid",
  ApplicationsReceivable: "Applications not yet paid in",
  RedemptionsPayable: "Redemptions not yet paid",
  ManagementFeePayable: "Management fee not yet paid",
  ExpensePayable: "Expense not yet paid",
  // adviser-portal-fund-pricing-errors PE34.
  CompensationReceivable: "Compensation not yet paid by the firm",
  CompensationPayable: "Compensation not yet paid to former unit holders",
  // adviser-portal-fund-tax FT36.
  TaxPayable: "Tax not yet paid to Inland Revenue",
  TaxReceivable: "Tax refund not yet received from Inland Revenue",
};
