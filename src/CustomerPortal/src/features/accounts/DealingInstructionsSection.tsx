import { Muted, Section, StatusBadge, type StatusTone } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type DealingInstruction, useGetAccountDealingInstructionsQuery } from "@/features/accounts/accountsApi";
import { TradeDocumentLink } from "@/features/accounts/TradeDocumentLink";
import { formatUnits } from "@/features/accounts/unitFormat";
import { formatMoney, formatNumber } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

const title = "Applications and redemptions";

/** What was asked for: money for an application; units, money or all the units for a redemption. */
function askedFor({ form, requestedAmount, requestedUnits, currency }: DealingInstruction) {
  if (form === "All") {
    return "All your units";
  }
  return form === "Units" ? `${formatUnits(requestedUnits ?? 0)} units` : formatMoney(requestedAmount ?? 0, currency);
}

/** C147: the words of a reason, the only one of fund-dealing R17. */
function reasonOf({ kind, rejectedReason }: DealingInstruction) {
  if (rejectedReason !== "NoUnits") {
    return undefined;
  }
  return kind === "Application" ? "The amount was too small for one unit." : "The account held no units.";
}

/** C145 to C147: the word of a status for the Customer, what it asks of them, and a sentence that follows the word. */
function statusOf(item: DealingInstruction): { word: string; tone: StatusTone; note?: string } {
  switch (item.status) {
    case "Waiting":
      return { word: "Waiting for its price", tone: "progress" };
    case "Dealt":
      return item.kind === "Redemption" && !item.settled
        ? { word: "Done.", tone: "done", note: "The money can be withdrawn once the fund has paid it." }
        : { word: "Done", tone: "done" };
    case "Rejected":
      return { word: "Not carried out", tone: "failed", note: reasonOf(item) };
    default:
      return { word: item.status, tone: "neutral" };
  }
}

/** C145: what an instruction was dealt at. One that is not dealt has none of the three. */
function resultOf({ units, price, amount, currency }: DealingInstruction) {
  return `${formatUnits(units ?? 0)} units at ${formatNumber(price ?? 0)}, ${formatMoney(amount ?? 0, currency)}`;
}

/** customer-portal-fund-units C144 to C147, C150: the Customer's applications for units and redemptions on an account held on the
 * platform. Nothing is drawn when there are none, or when the read failed (C151). */
export function DealingInstructionsSection({ accountId }: { accountId: string }) {
  const { data } = useGetAccountDealingInstructionsQuery(accountId);
  if (!data?.items.length) {
    return null;
  }

  return (
    <Section title={title}>
      <Muted>
        Your adviser enters these for you. Each gets the unit price of its pricing day, which is worked out after that day, so it
        is not known when the instruction is entered.
      </Muted>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label={title}>
            <TableHeader>
              <TableRow>
                <TableHead>Entered</TableHead>
                <TableHead>What</TableHead>
                <TableHead>Asked for</TableHead>
                <TableHead>Pricing day</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Result</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((item) => {
                const { word, tone, note } = statusOf(item);
                return (
                  <TableRow key={item.id}>
                    <TableCell>{formatInstant(item.enteredAt).slice(0, 10)}</TableCell>
                    <TableCell>
                      {item.kind}
                      <p className="min-w-32 text-xs whitespace-normal text-muted-foreground">{`${item.managedFundName} (${item.symbol})`}</p>
                    </TableCell>
                    <TableCell>{askedFor(item)}</TableCell>
                    <TableCell>{item.pricingDay}</TableCell>
                    <TableCell>
                      <StatusBadge status={word} tone={tone} />
                      {note ? <p className="mt-1 text-xs whitespace-normal text-muted-foreground">{note}</p> : null}
                    </TableCell>
                    <TableCell>
                      {item.status === "Dealt" ? (
                        // A cell does not wrap by itself: with these widths the six columns fit in a window of 1,280 px.
                        <div className="min-w-36 whitespace-normal">
                          {resultOf(item)}
                          <TradeDocumentLink name="Unit confirmation" document={item.documents.confirmation} />
                        </div>
                      ) : null}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {data.items.some((item) => item.kind === "Application" && item.status === "Waiting") ? (
        <Muted>The money of an application that waits stays in this account and is set aside for it.</Muted>
      ) : null}
      {data.totalCount > 20 ? (
        <Muted>The newest 20 are shown. Every one that was carried out is in the activity below.</Muted>
      ) : null}
    </Section>
  );
}
