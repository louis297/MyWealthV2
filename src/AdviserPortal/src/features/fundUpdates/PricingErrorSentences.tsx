import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";
import type { ReturnPricingError } from "@/features/fundUpdates/fundUpdatesApi";
import { errorOfReturnWords, percentText } from "@/features/fundUpdates/fundUpdateText";
import { formatUnitPrice } from "@/features/managedFunds/fundText";

/**
 * fund-update R14: the pricing errors of the unit prices that a return read, each with a link to the price of its day. The page of a
 * unit price does not name an error that is not material, so each has a link to the list of the errors too.
 */
export function PricingErrorSentences({ fundId, errors }: { fundId: string; errors: ReturnPricingError[] }) {
  const fund = `/managed-funds/${fundId}`;
  return (
    <ul className="flex list-disc flex-col gap-2 pl-5 text-sm">
      {errors.map(({ date, publishedPrice, correctPrice, errorPercent, status }) => (
        <li key={date}>
          {"The unit price of "}
          <Link to={`${fund}/unit-prices/${date}`} className={recordLinkClass}>{date}</Link>
          {` was ${formatUnitPrice(publishedPrice)}. A pricing error is recorded for that day, ${errorOfReturnWords[status] ?? status}: the correct price was ${formatUnitPrice(correctPrice)} (${percentText(errorPercent, 2)}). The return uses the published price. `}
          <Link to={`${fund}/pricing-errors`} className={recordLinkClass}>Pricing errors</Link>
        </li>
      ))}
    </ul>
  );
}
