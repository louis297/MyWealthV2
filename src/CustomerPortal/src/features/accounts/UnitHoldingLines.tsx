import type { ReactNode } from "react";
import type { DealingFund } from "@/features/accounts/accountsApi";
import { formatUnits } from "@/features/accounts/unitFormat";
import { formatNumber } from "@/shared/format/money";

/** customer-portal-fund-units C140 to C142: under the symbol of a holding of units, its fund, the last published price and
 * the units that a waiting redemption sets aside. */
export function UnitHoldingLines({ fund, reservedUnits }: { fund: DealingFund; reservedUnits: number }) {
  return (
    <>
      <Line>{`Units of ${fund.name}`}</Line>
      <Line>
        {fund.lastPrice ? (
          <>
            {`Unit price ${formatNumber(fund.lastPrice.price)} ${fund.baseCurrency} for `}
            <span className="whitespace-nowrap">{fund.lastPrice.date}</span>
          </>
        ) : (
          "No unit price is published yet."
        )}
      </Line>
      {reservedUnits > 0 ? <Line>{`${formatUnits(reservedUnits)} units are set aside for a redemption that waits.`}</Line> : null}
    </>
  );
}

/** A line wraps, where a cell does not: the quantity beside it stays in view in a narrow window. */
function Line({ children }: { children: ReactNode }) {
  return <p className="text-muted-foreground text-xs whitespace-normal">{children}</p>;
}
