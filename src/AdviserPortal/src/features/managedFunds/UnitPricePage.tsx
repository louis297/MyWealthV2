import { useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { type DialogField, FundDialog } from "@/features/managedFunds/FundDialog";
import { formatUnitPrice, useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { type UnitPrice, type UnitPriceDecision, useDecideUnitPriceMutation, useGetUnitPriceQuery } from "@/features/managedFunds/managedFundsApi";
import { basisWords, decisionWords, formatMove, holdReasonText, priceStatusWords } from "@/features/managedFunds/unitPriceText";
import { formatUnits } from "@/features/managedFunds/units";
import { differenceText, errorStatusWords, isDealt } from "@/features/pricingErrors/pricingErrorText";
import { canReadLedgerCheck } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

const reasonField: DialogField = { name: "Reason", label: "Reason", kind: "text", missing: "Enter a reason.", maxLength: 500 };

/** FU22: the stated value with the price and the move that the server worked out. */
function statedText(record: UnitPrice, money: (value: number, currency: string) => string) {
  const { netAssetValue, price, movePercent } = record.statedValue!;
  const move = movePercent === null ? "" : ` (${formatMove(movePercent)})`;
  return `Stated net asset value ${money(netAssetValue, record.currency)}, which gives a price of ${formatUnitPrice(price, record.priceDecimals)} ${record.currency}${move}`;
}

function Figures({ record, base }: { record: UnitPrice; base: string }) {
  const { money } = useMoney();
  const price = (value: number | null) => (value === null ? "None" : `${formatUnitPrice(value, record.priceDecimals)} ${record.currency}`);
  return (
    <Card>
      <CardContent>
        <DetailGrid>
          <DetailItem label="Price">{price(record.status === "Published" ? record.price : null)}</DetailItem>
          <DetailItem label="Basis">{basisWords[record.basis] ?? record.basis}</DetailItem>
          <DetailItem label="Net asset value">
            <Link to={`${base}/valuations/${record.date}`} className={recordLinkClass}>{money(record.netAssetValue, record.currency)}</Link>
            {record.valuationComplete ? null : <span className={cn("ml-2 text-xs", waitsClass)}>Incomplete</span>}
          </DetailItem>
          <DetailItem label="Units on issue at the end of the day before">{formatUnits(record.unitsOnIssue)}</DetailItem>
          <DetailItem label="Price worked out">{price(record.workedOutPrice)}</DetailItem>
          <DetailItem label="Last published price">
            {price(record.previous?.price ?? null)}
            {record.previous ? <span className="block text-xs text-muted-foreground">{`for ${record.previous.date}`}</span> : null}
          </DetailItem>
          <DetailItem label="Move">
            {record.movePercent === null ? "None" : (
              <>
                {formatMove(record.movePercent)}
                <span className="ml-2 text-xs text-muted-foreground">{`Limit ${record.priceMoveLimitPercent}%`}</span>
              </>
            )}
          </DetailItem>
          <DetailItem label="Worked out">{formatInstant(record.workedOutAt)}</DetailItem>
          {record.status === "Published" && record.publishedAt ? (
            <DetailItem label="Published">{formatInstant(record.publishedAt)}</DetailItem>
          ) : null}
        </DetailGrid>
      </CardContent>
    </Card>
  );
}

function HeldPrice({ record }: { record: UnitPrice }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <div data-slot="held-price" className="flex flex-col gap-2 text-sm">
      <p className={cn("font-medium", waitsClass)}>This price is held</p>
      <ul className="flex list-disc flex-col gap-1 pl-5">
        {record.holdReasons.map((reason) => (
          <li key={reason}>
            {holdReasonText(reason, record)}
            {reason === "RegisterDiffers" && canReadLedgerCheck(role) ? (
              <>
                {" "}
                <Link to="/ledger-check" className={recordLinkClass}>Open the ledger check</Link>
              </>
            ) : null}
          </li>
        ))}
      </ul>
      <Muted>
        While it is held the fund is not valued after this day, no application or redemption is dealt, and the accounts that hold
        units are not valued.
      </Muted>
    </div>
  );
}

function StatedValue({ record }: { record: UnitPrice }) {
  const { money } = useMoney();
  return record.statedValue ? (
    <Section title="Stated value">
      <div className="flex flex-col gap-1 text-sm">
        <p>{statedText(record, money)}</p>
        <p>{record.statedValue.reason}</p>
        <Muted>{`${record.statedValue.statedBy.name}, ${formatInstant(record.statedValue.statedAt)}`}</Muted>
        {record.status === "Held" ? <p className={waitsClass}>It waits for a second person.</p> : null}
      </div>
    </Section>
  ) : null;
}

function Decision({ record }: { record: UnitPrice }) {
  return record.decision ? (
    <Section title="Decision">
      <div className="flex flex-col gap-1 text-sm">
        <p>{decisionWords[record.decision.kind] ?? record.decision.kind}</p>
        <p>{record.decision.reason}</p>
        <Muted>{`${record.decision.decidedBy.name}, ${formatInstant(record.decision.decidedAt)}`}</Muted>
      </div>
    </Section>
  ) : null;
}

/** adviser-portal-fund-pricing-errors PE25: the pricing error that names the day. */
function PricingErrorOfDay({ record, base }: { record: UnitPrice; base: string }) {
  const { pricingError: error } = record;
  return error ? (
    <Section title="Pricing error">
      <div className="flex flex-col gap-1 text-sm">
        <p>
          {`A pricing error names this day: ${errorStatusWords[error.status] ?? error.status}. The price your firm states the day should have had is ${formatUnitPrice(error.correctPrice, record.priceDecimals)} ${record.currency}; the published price differs from it by ${differenceText(error.errorPercent)}. The published price stays as it is.`}
        </p>
        <p><Link to={`${base}/pricing-errors/${error.id}`} className={recordLinkClass}>Open the pricing error</Link></p>
      </div>
    </Section>
  ) : null;
}

/** adviser-portal-fund-pricing-errors PE25: a price that was published and worked out from a value has a check, and a dealt day that
 * no error names can be in one. */
function CheckLinks({ record }: { record: UnitPrice }) {
  const { fund, base, mayChange } = useFundPage();
  if (record.status !== "Published" || record.basis === "Launch") {
    return null;
  }
  const mayRecord = mayChange && record.pricingError === null && fund.unit !== null && isDealt(fund.unit, record.date);
  return (
    <>
      <Link to={`${base}/price-checks/${record.date}`} className={recordLinkClass}>Check this day</Link>
      {mayRecord ? (
        <Link to={`${base}/pricing-errors/new?days=${record.date}`} className={recordLinkClass}>Record a pricing error for this day</Link>
      ) : null}
    </>
  );
}

type Action = {
  name: string;
  sentences: string[];
  fields: DialogField[];
  decision: (values: Record<string, string>) => UnitPriceDecision;
};

/** FU20 to FU23: the ways out of a held price that the server allows now, for a TenantAdmin. */
function useActions(record: UnitPrice): Action[] {
  const me = useAppSelector((state) => state.session.currentUser?.id);
  const { money } = useMoney();
  const { rowVersion } = record;
  const actions: (Action | false)[] = [
    record.allowed.includes("Release") && {
      name: record.basis === "Launch" || record.workedOutPrice === null
        ? "Release at the launch price"
        : `Release at ${formatUnitPrice(record.workedOutPrice, record.priceDecimals)}`,
      sentences: [
        "The price is published as it was worked out and cannot be changed afterwards. Instructions that wait for this day are dealt at it.",
      ],
      fields: [reasonField],
      decision: ({ Reason }) => ({ action: "release", body: { reason: Reason, rowVersion } }),
    },
    record.allowed.includes("StateValue") && {
      name: "State a value",
      sentences: [
        "Another TenantAdmin must approve it before the price is published. The fund valuation of the day keeps the figure the platform worked out.",
      ],
      fields: [
        { name: "NetAssetValue", label: `Net asset value of this day, in ${record.currency}`, kind: "number", missing: "Enter the net asset value." },
        reasonField,
      ],
      decision: ({ NetAssetValue, Reason }) => ({
        action: "stated-value",
        body: { netAssetValue: Number(NetAssetValue), reason: Reason, rowVersion },
      }),
    },
    record.statedValue !== null && record.statedValue.statedBy.id !== me && {
      name: "Approve the stated value",
      sentences: [
        statedText(record, money),
        `The price is published at ${formatUnitPrice(record.statedValue.price, record.priceDecimals)} and cannot be changed afterwards.`,
      ],
      fields: [],
      decision: () => ({ action: "stated-value/approve", body: { rowVersion } }),
    },
    record.statedValue !== null && {
      name: "Withdraw the stated value",
      sentences: ["The price stays held until a person settles it another way."],
      fields: [],
      decision: () => ({ action: "stated-value/withdraw", body: { rowVersion } }),
    },
    record.allowed.includes("PassOver") && {
      name: "Pass the day over",
      sentences: ["This day gets no price, now or later. Instructions that wait for it get the price of the next pricing day."],
      fields: [reasonField],
      decision: ({ Reason }) => ({ action: "pass", body: { reason: Reason, rowVersion } }),
    },
  ];
  return actions.filter((action) => action !== false);
}

function Actions({ record, fundId, onConflict }: { record: UnitPrice; fundId: string; onConflict: () => void }) {
  const actions = useActions(record);
  const [decide] = useDecideUnitPriceMutation();
  const [asked, setAsked] = useState<Action | null>(null);
  const me = useAppSelector((state) => state.session.currentUser?.id);

  return (
    <div className="flex flex-col gap-2">
      {record.allowed.includes("Release") ? null : <Muted>State a value or pass the day over.</Muted>}
      {record.statedValue?.statedBy.id === me ? <Muted>A second person approves a value you stated.</Muted> : null}
      <div className="flex flex-wrap gap-2">
        {actions.map((action) => (
          <Button key={action.name} type="button" size="sm" variant="outline" onClick={() => setAsked(action)}>
            {action.name}
          </Button>
        ))}
      </div>
      {asked ? (
        <FundDialog
          title={asked.name}
          sentences={asked.sentences}
          fields={asked.fields}
          action={asked.name}
          send={(values) => decide({ fundId, date: record.date, decision: asked.decision(values) }).unwrap()}
          onConflict={onConflict}
          onClose={() => setAsked(null)}
        />
      ) : null}
    </div>
  );
}

/** adviser-portal-managed-funds "The unit price of a day" (FU19 to FU25; adviser-portal-fund-pricing-errors PE25). */
export function UnitPricePage() {
  const { date = "" } = useParams();
  const { fund, base, mayWrite } = useFundPage();
  const { data: record, error, refetch } = useGetUnitPriceQuery({ fundId: fund.id, date });
  // The day this page showed as held: a person settled it while the page was open.
  const [wasHeld, setWasHeld] = useState<string | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const all = <Link to={`${base}/unit-prices`} className={recordLinkClass}>All unit prices</Link>;

  if (record?.status === "Held" && wasHeld !== record.date) {
    setWasHeld(record.date);
  }
  if (isNotFound(error)) {
    return (
      <Section title={`Unit price of ${date}`}>
        <Muted>No unit price was worked out for this day: it is not a pricing day, or it is not priced yet.</Muted>
        <p className="text-sm">{all}</p>
      </Section>
    );
  }
  if (!record) {
    return <Muted>{error ? "The unit price could not be read." : "Loading…"}</Muted>;
  }

  const held = record.status === "Held";
  const words = priceStatusWords[record.status] ?? record.status;
  return (
    <div className="flex flex-col gap-6">
      <Section
        title={
          <span className="flex flex-wrap items-center gap-2">
            {`Unit price of ${record.date}`}
            {held ? <StatusBadge status={words} tone="attention" /> : <span className="text-sm font-normal text-muted-foreground">{words}</span>}
          </span>
        }
      >
        <Messages messages={messages} />
        {!held && wasHeld === record.date ? (
          <p className="text-sm">Settled. The next valuation run takes the fund up from here; it runs every day at 13:00 UTC.</p>
        ) : null}
        {held ? <HeldPrice record={record} /> : null}
        {held && mayWrite ? (
          <Actions
            record={record}
            fundId={fund.id}
            onConflict={() => {
              setMessages(["Another person changed this price. It is shown as it is now."]);
              void refetch();
            }}
          />
        ) : null}
        <Figures record={record} base={base} />
        <p className="flex flex-wrap gap-4 text-sm">
          {all}
          <CheckLinks record={record} />
        </p>
      </Section>
      <PricingErrorOfDay record={record} base={base} />
      <StatedValue record={record} />
      <Decision record={record} />
    </div>
  );
}
