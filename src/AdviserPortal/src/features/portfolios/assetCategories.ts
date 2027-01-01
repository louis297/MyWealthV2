import type { AssetCategoryRow } from "@/features/portfolios/portfoliosApi";

/** back-office-instruments BO-I14: the labels of the nine asset categories. */
const labels: Record<string, string> = {
  CashAndCashEquivalents: "Cash and cash equivalents",
  NewZealandFixedInterest: "New Zealand fixed interest",
  InternationalFixedInterest: "International fixed interest",
  AustralasianEquities: "Australasian equities",
  InternationalEquities: "International equities",
  ListedProperty: "Listed property",
  UnlistedProperty: "Unlisted property",
  Commodities: "Commodities",
  Other: "Other",
};

/** The nine asset categories, in the order in which every list has them. */
export const assetCategories = Object.keys(labels);

export const notCategorised = "Not categorised";

export function assetCategoryLabel(category: string): string {
  return labels[category] ?? category;
}

/** adviser-portal-portfolios P22, back-office-instruments BO-I16: the asset category of one Instrument in a table. */
export function assetCategoryText(rows: AssetCategoryRow[]): string {
  if (rows.length === 0) {
    return notCategorised;
  }
  return rows.length === 1 ? assetCategoryLabel(rows[0].category) : `Several (${rows.length})`;
}

/** P22: a share has up to 4 decimals and is shown with up to 2. */
export function shareText(share: number): string {
  return String(Math.round((share + Number.EPSILON) * 100) / 100);
}
