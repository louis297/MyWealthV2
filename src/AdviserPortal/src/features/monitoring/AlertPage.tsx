import { useState, type ReactNode } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { CloseAlertsDialog } from "@/features/monitoring/CloseAlertsDialog";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import {
  useCloseAlertsMutation,
  useGetMonitoringAlertQuery,
  useGetMonitoringAlertsQuery,
  type MonitoringAlert,
} from "@/features/monitoring/monitoringApi";
import {
  alertSentences,
  alertStatus,
  alertSummary,
  cannotTell,
  closingLabel,
  extraLines,
  hasSettingsNumbers,
  ruleLabel,
  useMoney,
} from "@/features/monitoring/monitoringLabels";
import { canAccessAccounts, canAccessInKindTransfers, canAccessTransactions, canAccessWithdrawals } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** The subject of an alert by its kind: the words, its page and who may open it. */
function subjectOf(kind: string, id: string): { word: string; to: string; may: (role: string | null | undefined) => boolean } | null {
  switch (kind) {
    case "Transaction":
      return { word: "The deposit", to: `/transactions/${id}`, may: canAccessTransactions };
    case "Withdrawal":
      return { word: "The withdrawal", to: `/withdrawals/${id}`, may: canAccessWithdrawals };
    case "InKindTransfer":
      return { word: "The transfer", to: `/transfers/${id}`, may: canAccessInKindTransfers };
    default:
      return null;
  }
}

/** A link for a caller who may open the page; otherwise the words as text. */
function MaybeLink({ to, may, children }: { to: string; may: boolean; children: ReactNode }) {
  return may ? (
    <Link to={to} className={recordLinkClass}>
      {children}
    </Link>
  ) : (
    <span>{children}</span>
  );
}

/** The alert itself: its words, who raised it, the band, the subject and the account, and its closing. */
function AlertBody({ alert }: { alert: MonitoringAlert }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const money = useMoney();
  const sentences = alertSentences(alert, money);
  const known = sentences.length > 0 || alert.rule === "RaisedByPerson";
  const cannot = cannotTell(alert.rule);
  const subject = alert.subject ? subjectOf(alert.subject.kind, alert.subject.id) : null;
  const customerId = alert.customer.id;
  return (
    <Card>
      <CardContent className="flex flex-col gap-3 text-sm">
        <p>
          <Link to={dueDiligenceRoute(customerId)} className={recordLinkClass}>
            {alert.customer.name}
          </Link>
        </p>
        {known ? (
          <p className="whitespace-pre-line break-words">{sentences.join(" ")}</p>
        ) : (
          // A rule the page does not know: its detail as the read gives it, field by field.
          <div className="flex flex-col">
            {Object.entries(alert.detail ?? {}).map(([key, value]) => (
              <span key={key}>{`${key}: ${typeof value === "object" ? JSON.stringify(value) : String(value)}`}</span>
            ))}
          </div>
        )}
        {extraLines(alert).map((line) => (
          <p key={line}>{line}</p>
        ))}
        {cannot ? <p className="text-muted-foreground">{cannot}</p> : null}
        <p>{`Raised ${formatInstant(alert.raisedAt)} by ${alert.raisedBy ? alert.raisedBy.name : "the platform's check"}`}</p>
        {alert.band ? <p>{`Watched as: ${alert.band}`}</p> : null}
        {subject || alert.accountId ? (
          <p className="flex flex-wrap gap-3">
            {subject && alert.subject ? (
              <MaybeLink to={subject.to} may={subject.may(role)}>
                {subject.word}
              </MaybeLink>
            ) : null}
            {alert.accountId ? (
              <MaybeLink to={`/accounts/${alert.accountId}`} may={canAccessAccounts(role)}>
                The account
              </MaybeLink>
            ) : null}
          </p>
        ) : null}
        {hasSettingsNumbers(alert.rule) ? (
          <p className="text-muted-foreground">
            The numbers are those of your firm's settings at that moment. A later change of the settings changes no alert.
          </p>
        ) : null}
        {alert.closed ? (
          <div className="flex flex-col gap-1 border-t pt-3">
            <p className="font-medium">{closingLabel(alert.closed.outcome)}</p>
            <p>{`by ${alert.closed.by.name} on ${formatInstant(alert.closed.at)}`}</p>
            <p className="whitespace-pre-line break-words">{alert.closed.note}</p>
          </div>
        ) : null}
        {alert.reviewReason ? (
          <p>
            This closing made the due diligence record due for review.{" "}
            <Link to={dueDiligenceRoute(customerId, "/review")} className={recordLinkClass}>
              Review
            </Link>
          </p>
        ) : null}
        {alert.suspicionRecords && alert.suspicionRecords.length > 0 ? (
          // Point 6: one plain link, with no number, no badge and no tone.
          <p>
            <Link to={`/suspicion-records?customerId=${customerId}`} className={recordLinkClass}>
              Suspicion records that name this alert
            </Link>
          </p>
        ) : null}
        <p className="flex flex-wrap gap-3">
          <Link to={dueDiligenceRoute(customerId)} className={recordLinkClass}>
            Account activity
          </Link>
          <Link to={`/suspicion-records/new?customerId=${customerId}&alerts=${alert.id}`} className={recordLinkClass}>
            Open a suspicion record
          </Link>
        </p>
      </CardContent>
    </Card>
  );
}

/**
 * adviser-portal-account-monitoring "Other alerts of this customer": the alerts of the Customer of this page but this
 * one, the open ones first, with a checkbox on each open one for "Close".
 */
function OtherAlerts({
  alert,
  ticked,
  onTick,
}: {
  alert: MonitoringAlert;
  ticked: MonitoringAlert[];
  onTick: (other: MonitoringAlert, on: boolean) => void;
}) {
  const money = useMoney();
  const [page, setPage] = useState(1);
  const list = useGetMonitoringAlertsQuery({ customerId: alert.customer.id, page, pageSize: 20 }, { refetchOnMountOrArgChange: true });
  const others = (list.data?.items ?? []).filter((item) => item.id !== alert.id);
  const ordered = [...others.filter((item) => item.status === "Open"), ...others.filter((item) => item.status !== "Open")];
  return (
    <Section title="Other alerts of this customer">
      {list.data && ordered.length === 0 ? (
        <Muted>No other alert of this customer.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>
                    <span className="sr-only">Close with this alert</span>
                  </TableHead>
                  <TableHead>Alert</TableHead>
                  <TableHead>Raised</TableHead>
                  <TableHead>Status</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {ordered.map((item) => {
                  const word = alertStatus(item);
                  const label = `${ruleLabel(item.rule)}, raised ${formatInstant(item.raisedAt)}`;
                  return (
                    <TableRow key={item.id}>
                      <TableCell>
                        {item.status === "Open" && alert.status === "Open" ? (
                          <input
                            type="checkbox"
                            aria-label={label}
                            className="size-4 accent-primary"
                            checked={ticked.some((other) => other.id === item.id)}
                            disabled={!ticked.some((other) => other.id === item.id) && ticked.length >= 49}
                            onChange={(event) => onTick(item, event.target.checked)}
                          />
                        ) : null}
                      </TableCell>
                      <TableCell className="min-w-64 max-w-md whitespace-normal break-words">
                        <Link to={`/monitoring-alerts/${item.id}`} className={recordLinkClass}>
                          {ruleLabel(item.rule)}
                        </Link>
                        <span className="block text-xs text-muted-foreground">{alertSummary(item, money)}</span>
                      </TableCell>
                      <TableCell className="min-w-32 whitespace-normal">
                        {item.raisedBy ? `${formatInstant(item.raisedAt)} by ${item.raisedBy.name}` : formatInstant(item.raisedAt)}
                      </TableCell>
                      <TableCell>
                        <StatusBadge status={word.word} tone={word.tone} />
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      {list.data && list.data.totalCount > list.data.pageSize ? (
        <Pager page={page} pageSize={list.data.pageSize} totalCount={list.data.totalCount} onPage={setPage} />
      ) : null}
    </Section>
  );
}

/**
 * adviser-portal-account-monitoring "One alert": the alert, its closing or the button to close it, and the other
 * alerts of the Customer. "Close" closes this alert and every ticked one, at most 50 (R21).
 */
export function AlertPage() {
  const { id = "" } = useParams();
  const alert = useGetMonitoringAlertQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [close, closing] = useCloseAlertsMutation();
  const [ticked, setTicked] = useState<MonitoringAlert[]>([]);
  const [dialog, setDialog] = useState(false);
  const [problems, setProblems] = useState<Problems>(noProblems);
  if (alert.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!alert.data) {
    return <Muted>Loading…</Muted>;
  }
  const current = alert.data;
  const word = alertStatus(current);
  const toClose = [current, ...ticked];

  async function onConfirm(outcome: string, note: string) {
    setProblems(noProblems);
    try {
      await close({ alerts: toClose.map((item) => item.id), outcome, note }).unwrap();
      setDialog(false);
      setTicked([]);
    } catch (error: unknown) {
      // errors.Alerts: a colleague closed one in between; the call's tags read the alert and the table again.
      setProblems(problemsOf(error, ["Alerts", "Outcome", "Note"]));
    }
  }

  return (
    <Page>
      <PageHeading
        title={ruleLabel(current.rule)}
        description={<StatusBadge status={word.word} tone={word.tone} />}
        actions={
          current.status === "Open" ? (
            <Button
              type="button"
              size="sm"
              onClick={() => {
                setProblems(noProblems);
                setDialog(true);
              }}
            >
              Close
            </Button>
          ) : null
        }
      />
      <Section title="The alert">
        <AlertBody alert={current} />
      </Section>
      <OtherAlerts
        alert={current}
        ticked={ticked}
        onTick={(other, on) => setTicked((list) => (on ? [...list, other] : list.filter((item) => item.id !== other.id)))}
      />
      {dialog ? (
        <CloseAlertsDialog
          alerts={toClose}
          busy={closing.isLoading}
          problems={problems}
          onConfirm={(outcome, note) => void onConfirm(outcome, note)}
          onClose={() => setDialog(false)}
        />
      ) : null}
    </Page>
  );
}
