import { useState } from "react";
import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound } from "@/features/dueDiligence/problems";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { PaymentsTable } from "@/features/tradeSettlements/PaymentsTable";
import { directionWords, settlementFailureWords, settlementStatusWords, settlementTone } from "@/features/unitDealing/dealingText";
import {
  type DealingBankAccount,
  type DealingSettlementDetail,
  useGetDealingSettlementQuery,
  usePayDealingSettlementMutation,
} from "@/features/unitDealing/unitDealingApi";
import { formatInstant } from "@/shared/time/instant";

const accountKindWords: Record<string, string> = { ClientMoneyAccount: "Client money account", FundBankAccount: "Fund bank account" };

function BankAccount({ account }: { account: DealingBankAccount | null }) {
  return account ? (
    <>
      <span className="block">{account.accountName}</span>
      {account.accountNumber ? <span className="block">{account.accountNumber}</span> : null}
      <span className="block text-xs text-muted-foreground">{accountKindWords[account.kind] ?? account.kind}</span>
    </>
  ) : (
    <>No active bank account</>
  );
}

function Instructions({ settlement }: { settlement: DealingSettlementDetail }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Instructions">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Amount</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {settlement.instructions.map((item) => (
              <TableRow key={item.id}>
                <TableCell>
                  <Link to={`/dealing-instructions/${item.id}`} className={recordLinkClass}>{item.customerName}</Link>
                </TableCell>
                <TableCell>{item.accountName}</TableCell>
                <TableCell numeric>{money(item.amount, settlement.currency)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-pricing-errors PE33: what a settlement of a compensation pays, in the place of the instructions. */
function CompensationLines({ settlement, base }: { settlement: DealingSettlementDetail; base: string }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Compensation lines">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {settlement.compensationLines.map((line) => (
              <TableRow key={line.id}>
                <TableCell>{line.customerName}</TableCell>
                <TableCell>{line.accountName}</TableCell>
                <TableCell numeric>{money(line.amount, settlement.currency)}</TableCell>
                <TableCell>
                  <Link to={`${base}/pricing-errors/${line.pricingErrorId}`} className={recordLinkClass}>Pricing error</Link>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

const awaitingCashSentences = {
  compensation:
    "The fund's account cannot pay this yet. The compensation is credited and the customers have it as unsettled cash. Sell holdings of the fund, then have it paid.",
  redemptions:
    "The fund's account cannot pay this yet. The redemptions are dealt and the customers have their money as unsettled cash. Sell holdings of the fund, then have it paid.",
};

const isCompensation = (settlement: DealingSettlementDetail) => settlement.direction === "Compensation";

/** What a settlement waits for, when it waits for a TenantAdmin (UD23). */
function Waits({ settlement }: { settlement: DealingSettlementDetail }) {
  if (settlement.status === "AwaitingCash") {
    return (
      <p className="text-sm">{isCompensation(settlement) ? awaitingCashSentences.compensation : awaitingCashSentences.redemptions}</p>
    );
  }
  return settlement.failure ? <p className="text-sm">{settlementFailureWords[settlement.failure] ?? settlement.failure}</p> : null;
}

/** The word of the pay of a settlement, which only two statuses have. */
const payWords: Record<string, string> = { AwaitingCash: "Pay", PaymentFailed: "Pay again" };

/** adviser-portal-fund-dealing "The page of a dealing settlement" (UD22, UD23; adviser-portal-fund-pricing-errors PE33), under the
 * header of its fund. */
export function DealingSettlementPage() {
  const { settlementId = "" } = useParams();
  const { fund, base, mayWrite } = useFundPage();
  const { data: settlement, error, refetch } = useGetDealingSettlementQuery({ fundId: fund.id, settlementId });
  const [pay] = usePayDealingSettlementMutation();
  const [asking, setAsking] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const { money } = useMoney();

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!settlement) {
    return <Muted>{error ? "The dealing settlement could not be read." : "Loading…"}</Muted>;
  }

  const action = mayWrite ? payWords[settlement.status] : undefined;
  const direction = directionWords[settlement.direction] ?? settlement.direction;
  return (
    <Section
      title={
        <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <span>{`${settlement.pricingDay}, ${direction.charAt(0).toLowerCase()}${direction.slice(1)}`}</span>
          <StatusBadge status={settlementStatusWords[settlement.status] ?? settlement.status} tone={settlementTone(settlement.status)} />
        </span>
      }
      actions={action ? <Button type="button" size="sm" onClick={() => setAsking(true)}>{action}</Button> : undefined}
    >
      <Messages messages={messages} />
      {isCompensation(settlement) ? <Muted>The pricing day of a compensation is the day the pricing errors were applied on.</Muted> : null}
      <Waits settlement={settlement} />
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Amount">{money(settlement.amount, settlement.currency)}</DetailItem>
            <DetailItem label="Reference">{settlement.reference}</DetailItem>
            <DetailItem label="From"><BankAccount account={settlement.payingAccount} /></DetailItem>
            <DetailItem label="To"><BankAccount account={settlement.receivingAccount} /></DetailItem>
            <DetailItem label="Paid">{settlement.paidAt ? formatInstant(settlement.paidAt) : "—"}</DetailItem>
            <DetailItem label="Received">{settlement.receivedAt ? formatInstant(settlement.receivedAt) : "—"}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      {isCompensation(settlement) ? (
        <Section title="Compensation lines">
          <CompensationLines settlement={settlement} base={base} />
        </Section>
      ) : (
        <Section title="Instructions">
          <Instructions settlement={settlement} />
        </Section>
      )}
      <Section title="Payments">
        <PaymentsTable payments={settlement.payments} />
      </Section>
      {asking && action ? (
        <FundDialog
          title={`${action === "Pay" ? "Pay this settlement" : "Pay this settlement again"}?`}
          sentences={[`${money(settlement.amount, settlement.currency)} is sent to the bank with the reference ${settlement.reference}.`]}
          action={action}
          send={() => pay({ fundId: fund.id, settlementId, rowVersion: settlement.rowVersion }).unwrap()}
          onDone={() => setMessages([])}
          onConflict={() => {
            setMessages(["This settlement changed in the meantime. It is shown as it is now."]);
            void refetch();
          }}
          onClose={() => setAsking(false)}
        />
      ) : null}
    </Section>
  );
}
