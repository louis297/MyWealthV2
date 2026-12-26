import { type ReactNode } from "react";
import { Link } from "react-router";
import { CustodyTag, recordLinkClass } from "@/components/portal";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import type { Account, AccountHolding } from "@/features/accounts/accountsApi";
import type { OrderPreview } from "@/features/orders/ordersApi";
import { availableBelowZeroLine } from "@/features/advisoryFees/advisoryFeeText";
import { OwnerCell } from "@/features/managedFunds/fundOfRecord";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

/** A card of the account column, with its title as a section title. */
function ColumnCard({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <Card size="sm">
      <CardHeader>
        <h2 className="text-sm font-semibold">{title}</h2>
      </CardHeader>
      <CardContent className="flex flex-col gap-2 text-sm">{children}</CardContent>
    </Card>
  );
}

/** adviser-portal-place-order PO11: the account, its Customer or its fund, the custody tag, the type and the currency. */
export function AccountCard({ account }: { account: Account }) {
  return (
    <ColumnCard title="Account">
      <Link to={`/accounts/${account.id}`} className={recordLinkClass}>
        {account.name}
      </Link>
      <OwnerCell row={account} customer={(customerId) => (
        <Link to={`/customers/${customerId}`} className="break-words underline-offset-4 hover:underline">
          {account.customerName}
        </Link>
      )} />
      <div className="flex flex-wrap items-center gap-2 text-muted-foreground">
        <CustodyTag custodyMode={account.custodyMode} />
        <span>{`${account.type} · ${account.currency}`}</span>
      </div>
    </ColumnCard>
  );
}

const saleNote = "A sale reserves no cash. The proceeds are added when the order is filled.";

/** `value` rounded to `places` decimals, without the float noise of a subtraction. */
export function roundTo(value: number, places: number) {
  const scale = 10 ** places;
  return Math.round(value * scale) / scale;
}

/** A label and its figure, the figure aligned right with tabular figures. */
function Figure({ label, strong, className, children }: { label: string; strong?: boolean; className?: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-3">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className={cn("text-right whitespace-nowrap tabular-nums", strong && "font-semibold", className)}>{children}</dd>
    </div>
  );
}

/**
 * adviser-portal-place-order "Cash" (PO12–PO14): a sum from Cash down to Available, in the account's currency. Reserved
 * and the unpaid fee are taken off, so they have a minus sign.
 */
export function CashCard({
  account,
  places,
  side,
  preview,
}: {
  account: Account;
  places: number | undefined;
  side: string;
  preview: OrderPreview | null;
}) {
  const money = (value: number) => formatMoney(value, account.currency, places ?? 2);
  const reserved = account.reservedCash ?? 0;
  const unpaidFee = account.unpaidAdvisoryFee ?? 0;
  const available = account.availableCash ?? account.cashBalance;
  const unsettled = account.unsettledCash ?? 0;
  return (
    <ColumnCard title="Cash">
      <dl className="flex flex-col gap-1.5">
        <Figure label="Cash">{money(account.cashBalance)}</Figure>
        {reserved !== 0 ? <Figure label="Reserved">{money(-reserved)}</Figure> : null}
        {unpaidFee > 0 ? <Figure label="Advisory fee unpaid">{money(-unpaidFee)}</Figure> : null}
        <Figure label="Available" strong>{money(available)}</Figure>
        {available < 0 ? <p className="text-xs text-muted-foreground">{availableBelowZeroLine}</p> : null}
        {unsettled !== 0 ? <Figure label="Not settled">{money(unsettled)}</Figure> : null}
        {preview && side === "Buy" && preview.maximumCost != null ? (
          // Roadmap Q13: what Available shows once the order is placed, which reserves the most it can cost (orders R12).
          <Figure label="Available after this order is placed" strong className="text-primary">
            {money(roundTo(preview.availableCash - preview.maximumCost, 4))}
          </Figure>
        ) : null}
      </dl>
      {preview && side === "Sell" ? (
        // A sell reserves no cash (orders R13), and what it brings is known at the fill (orders R9, R34).
        <p className="text-xs text-muted-foreground">
          {preview.currency === account.currency ? saleNote : `${saleNote} They are converted to ${account.currency} then.`}
        </p>
      ) : null}
    </ColumnCard>
  );
}

/** The instrument chosen in the form, and the quantity of the order while the page holds a preview. */
export type ChosenInstrument = { id: string; symbol: string; name: string; orderQuantity: number | null };

type HoldingLine = { instrumentId: string; symbol: string; name: string; quantity: number; reserved: number; unsettled: number };

/**
 * adviser-portal-place-order "Holdings" (PO15, PO16): the holdings of the account, and for the chosen instrument the
 * quantity when the order is filled. A buy of an instrument the account does not hold adds a line of 0 at the end.
 */
export function HoldingsCard({ holdings, side, chosen }: { holdings: AccountHolding[]; side: string; chosen: ChosenInstrument | null }) {
  const lines: HoldingLine[] = holdings.map((item) => ({
    instrumentId: item.instrumentId,
    symbol: item.symbol,
    name: item.name,
    quantity: item.quantity,
    reserved: item.reservedQuantity ?? 0,
    unsettled: item.unsettledQuantity ?? 0,
  }));
  if (chosen && side === "Buy" && !lines.some((line) => line.instrumentId === chosen.id)) {
    lines.push({ instrumentId: chosen.id, symbol: chosen.symbol, name: chosen.name, quantity: 0, reserved: 0, unsettled: 0 });
  }

  return (
    <ColumnCard title="Holdings">
      {lines.length === 0 ? (
        <p className="text-muted-foreground">No holdings.</p>
      ) : (
        <ul className="flex flex-col gap-2">
          {lines.map((line) => {
            const isChosen = line.instrumentId === chosen?.id;
            const after = isChosen && chosen.orderQuantity != null
              // orders R6: a quantity has at most 8 decimal places.
              ? roundTo(line.quantity + (side === "Buy" ? chosen.orderQuantity : -chosen.orderQuantity), 8)
              : null;
            return (
              <li key={line.instrumentId} className={cn("flex items-start justify-between gap-3", isChosen && "font-semibold")}>
                <div className="min-w-0">
                  <span>{line.symbol}</span>{" "}
                  <span className={cn("break-words", !isChosen && "text-muted-foreground")}>{line.name}</span>
                </div>
                <div className="flex flex-col items-end text-right">
                  {after == null ? (
                    <span className="text-right whitespace-nowrap tabular-nums">{line.quantity}</span>
                  ) : (
                    <div role="group" aria-label={`${line.quantity} now, ${after} when this order is filled`} className="flex flex-col items-end">
                      <span className="text-right whitespace-nowrap tabular-nums">{`${line.quantity} → ${after}`}</span>
                      <span className="text-xs font-normal text-muted-foreground">when this order is filled</span>
                    </div>
                  )}
                  {line.reserved !== 0 ? <span className="text-xs font-normal text-muted-foreground">{`${line.reserved} reserved`}</span> : null}
                  {line.unsettled !== 0 ? <span className="text-xs font-normal text-muted-foreground">{`${line.unsettled} not settled`}</span> : null}
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </ColumnCard>
  );
}
