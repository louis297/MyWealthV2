import type { ReactNode } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { recordLinkClass } from "@/components/portal";
import { adviceRoute } from "@/features/advice/adviceParts";
import type { AdviserDisclosure, CustomerDisclosures } from "@/features/disclosure/disclosureApi";
import { allGivenNow, sectionsInLine, stageLabel, stateLabel } from "@/features/disclosure/disclosureLabels";
import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { roles } from "@/features/session/roles";

/** The routes of the disclosure of a Customer, under the tab Advice. */
export function disclosureRoute(customerId: string, rest = "") {
  return adviceRoute(customerId, `/disclosure${rest}`);
}

/** An Adviser of whom the firm states nothing, with who writes it. */
export function NoAdviserStatement({ person }: { person: PersonRef }) {
  const mayWriteStatement = useAppSelector((state) => state.session.currentUser?.role) === roles.tenantAdmin;
  return (
    <div className="flex flex-wrap gap-x-3 text-sm">
      <p>{`Your firm has written no statement about ${person.name}.`}</p>
      {mayWriteStatement ? (
        <Link to={`/advisers/${person.id}`} className={recordLinkClass}>
          Write it
        </Link>
      ) : (
        <p>A TenantAdmin of your firm writes it.</p>
      )}
    </div>
  );
}

/** One stage: whether all of it was given, and else what was not and what changed. */
function StageLines({ read, stage, adviser }: { read: CustomerDisclosures; stage: string; adviser?: AdviserDisclosure }) {
  const sections = read.sections.filter((entry) => entry.stage === stage);
  const inState = (state: string) => sections.filter((entry) => entry.state === state).map((entry) => entry.section);
  const notGiven = inState("NotGiven");
  const changed = inState("Changed");
  const given = allGivenNow(stage === "NatureAndScope" ? read.natureAndScope : read.advice);
  const open = [
    sections.length === 0 ? "Your firm's statement has no text for it." : null,
    notGiven.length > 0 ? `Not given: ${sectionsInLine(notGiven)}.` : null,
    changed.length > 0 ? `Changed since it was given: ${sectionsInLine(changed)}.` : null,
    adviser && adviser.state !== "Given" ? `The statement about ${adviser.person.name}: ${stateLabel(adviser.state)}.` : null,
  ].filter((line) => line !== null);
  return (
    <div className="flex flex-col gap-1">
      <p>{`${stageLabel(stage)}: ${given ? "all given" : "not all given"}.`}</p>
      {given ? null : (
        <ul className="flex list-disc flex-col gap-1 pl-5">
          {open.map((line) => (
            <li key={line}>{line}</li>
          ))}
        </ul>
      )}
    </div>
  );
}

/** The lines in force, with the latest day a person gave something. */
function linesInWords({ lines }: CustomerDisclosures) {
  const days = lines.filter((line) => !line.withdrawn).map((line) => line.givenOn);
  if (days.length === 0) {
    return "Nothing is recorded as given.";
  }
  const latest = days.reduce((one, other) => (other > one ? other : one));
  return `${days.length} disclosure ${days.length === 1 ? "line" : "lines"}. The latest was given on ${latest}.`;
}

/**
 * adviser-portal-disclosure "The section Disclosure" (DS12, DS13): what the lines hold, in words and with no tone. The
 * platform counts what people recorded and says nothing about the law (advice-disclosure R41).
 */
export function DisclosureSummary({ read, children }: { read: CustomerDisclosures; children?: ReactNode }) {
  const asks = useAppSelector((state) => state.session.tenant?.disclosure?.adviceNeedsDisclosure ?? false);
  return (
    <div className="flex flex-col gap-3 text-sm">
      {read.statementVersion === 0 && read.adviser.state === "NoStatement" ? (
        <p>Your firm has no disclosure statement, so there is nothing to give yet.</p>
      ) : (
        <>
          <StageLines read={read} stage="NatureAndScope" adviser={read.adviser} />
          <StageLines read={read} stage="Advice" />
        </>
      )}
      <p>{linesInWords(read)}</p>
      {asks ? <p>Your firm gives advice only after the disclosure of the first stage.</p> : null}
      {children}
    </div>
  );
}

export const whatTheCountMeans =
  "This counts what people of your firm recorded as given. It does not say that the customer was given it in time, or that the texts hold what the regulations ask for.";
