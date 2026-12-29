import type { StatusTone } from "@/components/portal";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { ManagedFund } from "@/features/managedFunds/managedFundsApi";
import { formatAmount, formatMoney } from "@/shared/format/money";

// adviser-portal-managed-funds "Dates, amounts and words". Nothing is rounded here and nothing is worked out.

/** A unit price with the `priceDecimals` of its record; where a page has no record, with the decimals it has, at least 4: the
 * number as sent has no zeros at its end. */
export const formatUnitPrice = (price: number, decimals = 4) => formatAmount(price, decimals);

/** The tone of the status of a fund (adviser-portal-page-pass "Tones"). */
export const fundStatusTone = (status: string): StatusTone => (status === "Open" ? "done" : "neutral");

/** How an amount is shown in a currency, with its decimal places. */
export function useMoney() {
  const currencies = useGetCurrenciesQuery();
  const places = (currency: string) => currencies.data?.find((item) => item.code === currency)?.decimalPlaces;
  return {
    money: (value: number, currency: string) => formatMoney(value, currency, places(currency) ?? 2),
    amount: (value: number, currency: string) => formatAmount(value, places(currency) ?? 2),
  };
}

/** The text of something that waits for a person: the one tone of the pages of a fund. */
export const waitsClass = "text-status-attention-foreground";

/** adviser-portal-fund-pricing-errors PE26: how many pricing errors of a fund are open, and the list of them. Null with none. */
export const openErrorsOf = (fund: Pick<ManagedFund, "id" | "unit">) =>
  fund.unit && fund.unit.openPricingErrors > 0
    ? { sentence: `${fund.unit.openPricingErrors} pricing error(s) are open.`, to: `/managed-funds/${fund.id}/pricing-errors?open=true` }
    : null;

export const noUnitSentence = "This fund has no unit, so it has no price.";
