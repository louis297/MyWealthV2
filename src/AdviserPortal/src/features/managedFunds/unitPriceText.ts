import type { UnitPrice } from "@/features/managedFunds/managedFundsApi";

// adviser-portal-managed-funds "Dates, amounts and words": the words of a unit price record.

export const priceStatusWords: Record<string, string> = {
  Published: "Published",
  Held: "Held",
  NotPriced: "No price for this day",
};

export const basisWords: Record<string, string> = {
  NetAssetValue: "From the net asset value",
  Launch: "The launch price: no unit was on issue",
  StatedValue: "From a value stated by a person",
};

export const decisionWords: Record<string, string> = {
  Released: "Released as worked out",
  StatedValueApproved: "Published from a stated value",
  PassedOver: "Passed over",
};

const holdReasonWords: Record<string, string> = {
  IncompleteValuation: "The net asset value of this day leaves something out.",
  NoValue: "No price above 0 was worked out.",
  PriceMove: "The price moved more than the limit.",
  RegisterDiffers: "The unit register and the holdings of the accounts do not agree.",
  ValueWithoutUnits:
    "No unit is on issue, the fund has a value, and an application waits for this day. At the launch price the applicants of this day would own that value.",
};

/** The words of a hold reason. A row of the list has no limit, so only the page of a day says by how much the price moved. */
export function holdReasonText(reason: string, record?: Pick<UnitPrice, "movePercent" | "priceMoveLimitPercent">) {
  return reason === "PriceMove" && record && record.movePercent !== null
    ? `The price moved by ${record.movePercent}% from the last published price, more than the limit of ${record.priceMoveLimitPercent}%.`
    : (holdReasonWords[reason] ?? reason);
}

/** "+0.31%", "-0.12%", "0%": a move as the server worked it out. */
export const formatMove = (percent: number) => `${percent > 0 ? "+" : ""}${percent}%`;
