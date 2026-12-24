import { Prose } from "@/features/advice/adviceParts";
import type { AdviserStatementValues } from "@/features/disclosure/disclosureApi";
import { financialAdviserSentence, noEventSentence } from "@/features/disclosure/disclosureLabels";
import { formatInstant } from "@/shared/time/instant";

/** The routes of the statement about one Adviser, for a TenantAdmin. */
export function adviserStatementRoute(adviserId: string, rest: string) {
  return `/advisers/${adviserId}/statement/${rest}`;
}

/** The reliability events as they were typed, over the whole width. */
export function ReliabilityEvents({ children }: { children: string }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-xs text-muted-foreground">Reliability events</p>
      <Prose>{children}</Prose>
    </div>
  );
}

/** The two things a firm states about an Adviser: in the words of a sentence, and the events as they were typed. */
export function StatementValues({ name, values }: { name: string; values: AdviserStatementValues }) {
  return (
    <>
      <p className="text-sm">{financialAdviserSentence(name, values.financialAdviser === true)}</p>
      {values.reliability === null ? (
        <p className="text-sm">{noEventSentence(name)}</p>
      ) : (
        <ReliabilityEvents>{values.reliability}</ReliabilityEvents>
      )}
    </>
  );
}

/** One version as a TenantAdmin reads it. */
export function AdviserStatementLines({
  statement,
}: {
  statement: AdviserStatementValues & {
    adviser: { name: string };
    version: number;
    changedIn: number | null;
    writtenBy: { name: string } | null;
    writtenAt: string | null;
  };
}) {
  return (
    <>
      <p className="text-sm">
        {`Version ${statement.version}, written ${formatInstant(statement.writtenAt ?? "")} by ${statement.writtenBy?.name ?? ""}`}
      </p>
      <StatementValues name={statement.adviser.name} values={statement} />
      <p className="text-xs text-muted-foreground">{`Last changed materially in version ${statement.changedIn}`}</p>
    </>
  );
}
