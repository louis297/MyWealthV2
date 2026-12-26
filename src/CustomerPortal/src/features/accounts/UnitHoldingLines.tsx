import type { DealingFund } from "@/features/accounts/accountsApi";
import { formatUnits } from "@/features/accounts/unitFormat";
import { formatNumber } from "@/shared/format/money";

/** customer-portal-fund-units C140 to C142: under the symbol of a holding of units, its fund, the last published price and
 * the units that a waiting redemption sets aside. */
export function UnitHoldingLines({ fund, reservedUnits }: { fund: DealingFund; reservedUnits: number }) {
  return (
    <>
      <p className="text-muted-foreground text-xs">{`Units of ${fund.name}`}</p>
      <p className="text-muted-foreground text-xs">
        {fund.lastPrice
          ? `Unit price ${formatNumber(fund.lastPrice.price)} ${fund.baseCurrency} for ${fund.lastPrice.date}`
          : "No unit price is published yet."}
      </p>
      {reservedUnits > 0 ? (
        <p className="text-muted-foreground text-xs">
          {`${formatUnits(reservedUnits)} units are set aside for a redemption that waits.`}
        </p>
      ) : null}
    </>
  );
}
