import { useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { canReadManagedFunds, isComplianceOfficer } from "@/features/session/roles";
import { askedFor, instructionStatus, instructionTone, kindWords, moneyOnItsWay, rejectedWords } from "@/features/unitDealing/dealingText";
import { FundName } from "@/features/unitDealing/FundName";
import { UnitConfirmation } from "@/features/unitDealing/UnitConfirmation";
import {
  type DealingInstructionDetail,
  useCancelDealingInstructionMutation,
  useGetDealingInstructionQuery,
} from "@/features/unitDealing/unitDealingApi";
import { formatInstant } from "@/shared/time/instant";

/** UD16, UD17: what a dealt instruction was dealt at, and what came of it. */
function Deal({ item }: { item: DealingInstructionDetail }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { money } = useMoney();
  return (
    <Section title="Deal">
      <Card>
        <CardContent className="flex flex-col gap-3">
          <DetailGrid>
            <DetailItem label="Units">{item.units === null ? null : formatUnits(item.units)}</DetailItem>
            <DetailItem label="Price per unit">{item.price === null ? null : `${formatUnitPrice(item.price)} ${item.currency}`}</DetailItem>
            <DetailItem label="Amount">{item.amount === null ? null : money(item.amount, item.currency)}</DetailItem>
            <DetailItem label="Dealt">{item.dealtAt === null ? null : formatInstant(item.dealtAt)}</DetailItem>
          </DetailGrid>
          {item.allUnits ? <p className="text-sm">This redemption took all the units of the account.</p> : null}
          {moneyOnItsWay(item) ? (
            <p className="text-sm">The fund has not paid this money into the client money account yet. It can buy, and cannot be withdrawn.</p>
          ) : null}
          <div className="flex flex-wrap gap-4 text-sm">
            {item.transactionId ? <Link to={`/transactions/${item.transactionId}`} className={recordLinkClass}>Transaction</Link> : null}
            {item.dealingSettlementId && canReadManagedFunds(role) ? (
              <Link to={`/managed-funds/${item.managedFundId}/dealing/settlements/${item.dealingSettlementId}`} className={recordLinkClass}>
                Dealing settlement
              </Link>
            ) : null}
          </div>
          <UnitConfirmation document={item.documents.confirmation} />
        </CardContent>
      </Card>
    </Section>
  );
}

/** What is said of an instruction by its status (UD15, UD18). */
function StatusSentences({ item }: { item: DealingInstructionDetail }) {
  if (item.status === "Waiting") {
    return (
      <div className="flex flex-col gap-1 text-sm">
        <p>{`It waits for the price of ${item.pricingDay}, which is worked out after that day.`}</p>
        {item.canCancel ? null : <p>The cut-off has passed, so it cannot be cancelled.</p>}
      </div>
    );
  }
  if (item.status === "Cancelled") {
    return (
      <p className="text-sm">
        {`Cancelled${item.cancelledBy ? ` by ${item.cancelledBy.name}` : ""}${item.cancelledAt ? `, ${formatInstant(item.cancelledAt)}` : ""}`}
      </p>
    );
  }
  return item.status === "Rejected" ? (
    <div className="flex flex-col gap-1 text-sm">
      <p>{rejectedWords(item)}</p>
      <p>Nothing was booked.</p>
    </div>
  ) : null;
}

/** adviser-portal-fund-dealing "The page of an instruction" (UD14 to UD18). */
export function DealingInstructionPage() {
  const { id = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: item, error, refetch } = useGetDealingInstructionQuery(id, { skip: !id });
  const [cancel] = useCancelDealingInstructionMutation();
  const [asking, setAsking] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const { money } = useMoney();

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!item) {
    return <Muted>{error ? "The instruction could not be read." : "Loading…"}</Muted>;
  }

  const kind = kindWords[item.kind] ?? item.kind;
  const one = kind.toLowerCase();
  return (
    <Page className="max-w-4xl">
      <PageHeading
        title={
          <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span>
              {`${kind} for `}
              <FundName item={item} />
            </span>
            <StatusBadge status={instructionStatus(item)} tone={instructionTone(item)} />
          </span>
        }
        actions={item.status === "Waiting" && item.canCancel && !isComplianceOfficer(role) ? (
          <Button type="button" size="sm" variant="outline" onClick={() => setAsking(true)}>
            Cancel
          </Button>
        ) : null}
      />
      <Messages messages={messages} />
      <StatusSentences item={item} />
      <Card>
        <CardContent className="flex flex-col gap-3">
          <DetailGrid>
            <DetailItem label="Customer">
              <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>{item.customerName}</Link>
            </DetailItem>
            <DetailItem label="Account">
              <Link to={`/accounts/${item.accountId}`} className={recordLinkClass}>{item.accountName}</Link>
            </DetailItem>
            <DetailItem label="Asked for">{askedFor(item, money)}</DetailItem>
            <DetailItem label="Pricing day">{item.pricingDay}</DetailItem>
            <DetailItem label="Cut-off">{formatInstant(item.cutOffAt)}</DetailItem>
            <DetailItem label="Entered">{`${formatInstant(item.enteredAt)}${item.enteredBy ? ` by ${item.enteredBy.name}` : ""}`}</DetailItem>
            <DetailItem label="Memo">{item.memo ?? "—"}</DetailItem>
          </DetailGrid>
          {item.firstPricingDay !== item.pricingDay ? (
            <p className="text-sm">
              {`First set for ${item.firstPricingDay}. That day had no price, so the instruction moved on. Its cut-off has passed.`}
            </p>
          ) : null}
        </CardContent>
      </Card>
      {item.status === "Dealt" ? <Deal item={item} /> : null}
      {asking ? (
        <FundDialog
          title={`Cancel this ${one}?`}
          sentences={["Nothing is booked, and what it reserved is free again. It cannot be taken back."]}
          action={`Cancel the ${one}`}
          dismiss="Keep it"
          send={() => cancel({ id, rowVersion: item.rowVersion }).unwrap()}
          onDone={() => setMessages([])}
          onConflict={() => {
            setMessages([`This ${one} changed in the meantime. It is shown as it is now.`]);
            void refetch();
          }}
          onClose={() => setAsking(false)}
        />
      ) : null}
    </Page>
  );
}
