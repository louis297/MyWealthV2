import type { DealingFund } from "@/features/accounts/accountsApi";
import { formatNumber } from "@/shared/format/money";

/** customer-portal-fund-units C140, C141: under the symbol of a holding of units, its fund and the last published price. */
export function UnitHoldingLines({ fund }: { fund: DealingFund }) {
  return (
    <>
      <p className="text-muted-foreground text-xs">{`Units of ${fund.name}`}</p>
      <p className="text-muted-foreground text-xs">
        {fund.lastPrice
          ? `Unit price ${formatNumber(fund.lastPrice.price)} ${fund.baseCurrency} for ${fund.lastPrice.date}`
          : "No unit price is published yet."}
      </p>
    </>
  );
}
