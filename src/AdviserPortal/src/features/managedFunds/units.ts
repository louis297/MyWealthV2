import { formatAmount } from "@/shared/format/money";

/** adviser-portal-managed-funds "Dates, amounts and words": a number of units with the decimals it has, at least 4. */
export const formatUnits = (units: number) => formatAmount(units, 4);
