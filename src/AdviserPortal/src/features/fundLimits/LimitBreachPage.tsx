import { type ReactNode, useState } from "react";
import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { FirmText } from "@/features/fundLimits/FirmText";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import {
  type LimitBreach,
  useEndLimitBreachMutation,
  useGetLimitBreachQuery,
  useWithdrawLimitBreachMutation,
} from "@/features/fundLimits/fundLimitsApi";
import {
  breachStatusTone,
  breachStatusWords,
  daysText,
  endReasonWords,
  groupWords,
  limitWords,
  measureText,
  rangeWords,
  sourceWords,
} from "@/features/fundLimits/fundLimitText";
import { LimitBreachAssessments } from "@/features/fundLimits/LimitBreachAssessments";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney } from "@/features/managedFunds/fundText";
import { formatInstant } from "@/shared/time/instant";
import { utcDate } from "@/shared/time/days";
import { cn } from "cn";

const isMeasured = (breach: LimitBreach) => breach.source === "Measured";

function AllBreaches() {
  const { base } = useFundLimitsPage();
  return <Link to={base} className={recordLinkClass}>All breaches</Link>;
}

/** A sentence inside the grid: a value of it breaks anywhere, as an id does. */
function Words({ children, small = false }: { children: ReactNode; small?: boolean }) {
  return <span className={cn("block break-normal", small ? "text-xs text-muted-foreground" : null)}>{children}</span>;
}

/** A day of a measured breach has a check, which the day opens. */
function DayOfBreach({ breach, day }: { breach: LimitBreach; day: string }) {
  const { base } = useFundLimitsPage();
  return isMeasured(breach) ? <Link to={`${base}/checks/${day}`} className={recordLinkClass}>{day}</Link> : <>{day}</>;
}

function LastDay({ breach }: { breach: LimitBreach }) {
  if (breach.lastDay === null) {
    return <>Not ended</>;
  }
  return (
    <Words>
      <DayOfBreach breach={breach} day={breach.lastDay} />
      {isMeasured(breach) && breach.status === "Open" ? ", the last day a check read it outside" : null}
    </Words>
  );
}

/** FL9: every field of the breach, by its source. */
function BreachGrid({ breach }: { breach: LimitBreach }) {
  const { money } = useMoney();
  const { kind, firstMeasured, peakMeasured, lastMeasured } = breach;
  return (
    <Card>
      <CardContent>
        <DetailGrid>
          <DetailItem label="Group">{groupWords[breach.group] ?? breach.group}</DetailItem>
          <DetailItem label="Source">{sourceWords[breach.source] ?? breach.source}</DetailItem>
          <DetailItem label="Status">
            <StatusBadge status={breachStatusWords[breach.status] ?? breach.status} tone={breachStatusTone(breach.status)} />
            {breach.status === "Ended" ? <Words>{endReasonWords(breach)}</Words> : null}
          </DetailItem>
          <DetailItem label="First day"><DayOfBreach breach={breach} day={breach.firstDay} /></DetailItem>
          <DetailItem label="Last day"><LastDay breach={breach} /></DetailItem>
          {breach.days === null ? null : (
            <DetailItem label="Days">
              {daysText(breach.days)}
              <Words small>Calendar days. A day that could not be checked is not counted.</Words>
            </DetailItem>
          )}
          <DetailItem label="Found">
            <Words>
              {isMeasured(breach)
                ? `The check that found it was stored ${formatInstant(breach.foundAt)}.`
                : `Recorded by ${breach.recordedBy?.name}, ${formatInstant(breach.foundAt)}`}
            </Words>
          </DetailItem>
          <DetailItem label="Net asset value on the first day">
            {breach.netAssetValueOnFirstDay === null ? "Not available" : money(breach.netAssetValueOnFirstDay, breach.currency)}
          </DetailItem>
          {isMeasured(breach) ? <DetailItem label="Range on the first day">{rangeWords(breach)}</DetailItem> : null}
          {firstMeasured !== null && peakMeasured !== null && lastMeasured !== null ? (
            <DetailItem label="Measured">
              <Words>{`First ${measureText(kind, firstMeasured)}`}</Words>
              <Words>{`Furthest from the range ${measureText(kind, peakMeasured)}`}</Words>
              <Words>{`Last ${measureText(kind, lastMeasured)}`}</Words>
            </DetailItem>
          ) : null}
          {breach.title === null ? null : <DetailItem label="Title"><FirmText>{breach.title}</FirmText></DetailItem>}
          {breach.description === null ? null : <DetailItem label="Description"><FirmText>{breach.description}</FirmText></DetailItem>}
        </DetailGrid>
      </CardContent>
    </Card>
  );
}

/** FL11, FL12: what a TenantAdmin does to the breach, on an Open and on a Closed fund. A check alone ends a measured breach. */
function Actions({ breach, onStart, onConflict }: { breach: LimitBreach; onStart: () => void; onConflict: () => void }) {
  const { fund, base } = useFundLimitsPage();
  const [end] = useEndLimitBreachMutation();
  const [withdraw] = useWithdrawLimitBreachMutation();
  const [open, setOpen] = useState<"end" | "withdraw" | null>(null);
  const ids = { fundId: fund.id, breachId: breach.id };
  const { rowVersion } = breach;
  const dialog = { onConflict, onClose: () => setOpen(null) };

  function start(what: "end" | "withdraw") {
    onStart();
    setOpen(what);
  }

  if (breach.status === "Withdrawn") {
    return null;
  }
  return (
    <>
      <div data-slot="breach-actions" className="flex flex-wrap gap-2">
        <Link to={`${base}/breaches/${breach.id}/assess`} className={cn(buttonVariants({ size: "sm" }))}>
          {breach.assessed ? "Assess again" : "Assess"}
        </Link>
        {!isMeasured(breach) && breach.status === "Open" ? (
          <Button type="button" size="sm" variant="outline" onClick={() => start("end")}>End</Button>
        ) : null}
        {isMeasured(breach) ? null : <Button type="button" size="sm" variant="outline" onClick={() => start("withdraw")}>Withdraw</Button>}
      </div>
      {open === "end" ? (
        <FundDialog
          {...dialog}
          title="End this breach?"
          sentences={["The breach is ended with this last day. It can still be assessed, and withdrawn."]}
          fields={[{ name: "LastDay", label: "Last day", kind: "date", min: breach.firstDay, max: utcDate(), missing: "Give the last day." }]}
          action="End"
          send={({ LastDay }) => end({ ...ids, body: { lastDay: LastDay, rowVersion } }).unwrap()}
        />
      ) : null}
      {open === "withdraw" ? (
        <FundDialog
          {...dialog}
          title="Withdraw this breach?"
          sentences={[
            "Withdraw a breach that was recorded by mistake. It is kept with your reason, and from then on it is in no count, on no quarter end and in no report. This cannot be undone.",
          ]}
          fields={[{ name: "Reason", label: "Reason", kind: "text", maxLength: 500, missing: "Give a reason." }]}
          action="Withdraw"
          send={({ Reason }) => withdraw({ ...ids, body: { reason: Reason, rowVersion } }).unwrap()}
        />
      ) : null}
    </>
  );
}

/** adviser-portal-fund-limits "The page of a breach" (FL9 to FL12). */
export function LimitBreachPage() {
  const { breachId = "" } = useParams();
  const { fund, mayWrite } = useFundLimitsPage();
  const { data: breach, error, refetch } = useGetLimitBreachQuery({ fundId: fund.id, breachId }, { refetchOnMountOrArgChange: true });
  const [changed, setChanged] = useState(false);

  if (isNotFound(error)) {
    return (
      <div className="flex flex-col gap-2 text-sm">
        <Muted>Not found</Muted>
        <p><AllBreaches /></p>
      </div>
    );
  }
  if (!breach) {
    return <Muted>{error ? "The breach could not be read." : "Loading…"}</Muted>;
  }

  function onConflict() {
    setChanged(true);
    void refetch();
  }

  return (
    <div className="flex flex-col gap-6">
      <Section title={limitWords(breach)} actions={mayWrite ? <Actions breach={breach} onStart={() => setChanged(false)} onConflict={onConflict} /> : null}>
        <Messages messages={changed ? ["Another person changed this breach. Check it and try again."] : []} />
        {breach.withdrawn ? (
          <div className="flex flex-col gap-1 text-sm">
            <p className="break-words whitespace-pre-line">
              {`Withdrawn by ${breach.withdrawn.by.name}, ${formatInstant(breach.withdrawn.at)}: ${breach.withdrawn.reason}`}
            </p>
            <p>A withdrawn breach is in no count, on no quarter end and in no report.</p>
          </div>
        ) : null}
        {isMeasured(breach) && breach.status === "Open" ? (
          <Muted>The platform ends this breach when a check reads the limit inside its range. No person ends it.</Muted>
        ) : null}
        <BreachGrid breach={breach} />
        {mayWrite && isMeasured(breach) ? <Muted>The platform measured this breach. A check ends it, and it cannot be withdrawn.</Muted> : null}
        <p className="text-sm"><AllBreaches /></p>
      </Section>
      <LimitBreachAssessments breach={breach} />
    </div>
  );
}
