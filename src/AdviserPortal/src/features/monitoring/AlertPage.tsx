import type { ReactNode } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { useGetMonitoringAlertQuery, type MonitoringAlert } from "@/features/monitoring/monitoringApi";
import {
  alertSentences,
  alertStatus,
  cannotTell,
  closingLabel,
  extraLines,
  hasSettingsNumbers,
  ruleLabel,
  useMoney,
} from "@/features/monitoring/monitoringLabels";
import { canAccessAccounts, canAccessInKindTransfers, canAccessTransactions, canAccessWithdrawals } from "@/features/session/roles";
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
 * adviser-portal-account-monitoring "One alert": the alert, its closing or the button to close it, and the other
 * alerts of the Customer.
 */
export function AlertPage() {
  const { id = "" } = useParams();
  const alert = useGetMonitoringAlertQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  if (alert.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!alert.data) {
    return <Muted>Loading…</Muted>;
  }
  const word = alertStatus(alert.data);
  return (
    <Page>
      <PageHeading title={ruleLabel(alert.data.rule)} description={<StatusBadge status={word.word} tone={word.tone} />} />
      <Section title="The alert">
        <AlertBody alert={alert.data} />
      </Section>
    </Page>
  );
}
