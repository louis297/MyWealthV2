import type { ReactNode } from "react";
import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type {
  Address,
  CurrentSubmission,
  Decision,
  Discarded,
  Enhanced,
  Entity,
  IdentityCheck,
  IdentityDocument,
  Person,
  Relationship,
  Returned,
  Verification,
} from "@/features/dueDiligence/dueDiligenceApi";
import {
  circumstanceLabel,
  documentTypeLabel,
  examinedLabel,
  holderKindLabel,
  indicatorLabel,
  legalName,
  levelLabel,
  methodLabel,
  recordStatus,
  riskRatingLabel,
} from "@/features/dueDiligence/dueDiligenceLabels";
import { RelianceLines } from "@/features/dueDiligence/RelianceLines";
import { VerificationLinkLines } from "@/features/dueDiligence/VerificationLinkLines";
import { formatMoney } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

/** The routes under the tab Due diligence of a Customer. */
export function dueDiligenceRoute(customerId: string, rest = "") {
  return `/customers/${customerId}/due-diligence${rest}`;
}

export function documentRoute(customerId: string, documentId: string) {
  return dueDiligenceRoute(customerId, `/documents/${documentId}`);
}

export function submissionRoute(customerId: string, number: number) {
  return dueDiligenceRoute(customerId, `/submissions/${number}`);
}

/** adviser-portal-due-diligence-entities "Routes": the page of one party. */
export function partyRoute(customerId: string, partyId: string) {
  return dueDiligenceRoute(customerId, `/parties/${partyId}`);
}

/** A line of the status card. */
export function Line({ children }: { children: ReactNode }) {
  return <p className="text-sm">{children}</p>;
}

/** A sentence in the tone `attention`, as text. */
export function AttentionText({ children }: { children: ReactNode }) {
  return <span className="text-status-attention-foreground">{children}</span>;
}

export function StatusWord({ status }: { status: string }) {
  const state = recordStatus(status);
  return <StatusBadge status={state.word} tone={state.tone} />;
}

/**
 * adviser-portal-due-diligence-enhanced "The status card": the indicators a decision kept (due-diligence-enhanced
 * R29), "Nothing." for an empty list, and no row for a decision from before KY5, which kept none.
 */
function HeldAtDecision({ indicators }: { indicators: string[] | null | undefined }) {
  if (indicators === null || indicators === undefined) {
    return null;
  }
  return (
    <div className="text-sm">
      <p>What the platform held at the decision:</p>
      {indicators.length === 0 ? (
        <p className="pl-4">Nothing.</p>
      ) : (
        indicators.map((name) => (
          <p key={name} className="pl-4">
            {indicatorLabel(name)}
          </p>
        ))
      )}
    </div>
  );
}

/**
 * adviser-portal-due-diligence-screening "A decision": whether the record was screened at the decision (R39), shown to
 * everyone who reads the decision; no row for a decision from before KY6.
 */
function ScreenedAtDecision({ screened }: { screened: boolean | null | undefined }) {
  if (screened === null || screened === undefined) {
    return null;
  }
  return <Line>Screened at the decision: {screened ? "yes" : "no"}</Line>;
}

/** adviser-portal-due-diligence "The decision": what the read carries of it, and nothing in place of what it leaves out. */
export function DecisionLines({ decision }: { decision: Decision }) {
  const by = `${decision.by.name} on ${formatInstant(decision.at)}`;
  if (decision.outcome === "Declined") {
    return (
      <>
        <Line>Declined by {by}</Line>
        <Line>Adviser at the decision: {decision.adviser.name}</Line>
        {decision.note ? <Line>Note: {decision.note}</Line> : null}
        <ScreenedAtDecision screened={decision.screened} />
        <HeldAtDecision indicators={decision.indicators} />
      </>
    );
  }
  return (
    <>
      <Line>Approved by {by}</Line>
      {decision.level ? <Line>{levelLabel(decision.level)}</Line> : null}
      <Line>Adviser at the decision: {decision.adviser.name}</Line>
      {decision.riskRating ? <Line>Risk rating: {riskRatingLabel(decision.riskRating)}</Line> : null}
      {decision.riskRatingReason ? <Line>Reason for the rating: {decision.riskRatingReason}</Line> : null}
      {decision.note ? <Line>Note: {decision.note}</Line> : null}
      <ScreenedAtDecision screened={decision.screened} />
      <HeldAtDecision indicators={decision.indicators} />
    </>
  );
}

/** The lines of a submission: submitted, returned, the decision, discarded. */
export function SubmissionLines({
  submission,
}: {
  submission: Pick<CurrentSubmission, "status" | "submittedBy" | "submittedAt" | "returned" | "decision"> & {
    discarded?: Discarded | null;
  };
}) {
  const decided = ["Submitted", "Approved", "Declined"].includes(submission.status);
  return (
    <>
      {decided && submission.submittedBy && submission.submittedAt ? (
        <Line>
          Submitted by {submission.submittedBy.name} on {formatInstant(submission.submittedAt)}
        </Line>
      ) : null}
      {submission.returned ? <ReturnedLines returned={submission.returned} /> : null}
      {submission.decision ? <DecisionLines decision={submission.decision} /> : null}
      {submission.discarded ? (
        <Line>
          Discarded by {submission.discarded.by.name} on {formatInstant(submission.discarded.at)}
        </Line>
      ) : null}
    </>
  );
}

function ReturnedLines({ returned }: { returned: Returned }) {
  return (
    <>
      <Line>
        Returned by {returned.by.name} on {formatInstant(returned.at)}
      </Line>
      <p className="text-sm text-muted-foreground">{returned.note}</p>
    </>
  );
}

/** The newest verification in force of a party that covers a particular. */
function newestCovering(verifications: Verification[], particular: string) {
  return verifications
    .filter((item) => !item.withdrawn && item.verifies.includes(particular))
    .sort((a, b) => (a.verifiedOn === b.verifiedOn ? b.recordedAt.localeCompare(a.recordedAt) : b.verifiedOn.localeCompare(a.verifiedOn)))[0];
}

/** Beside a particular: who verified it and when, or "Not verified" when `unverified` names it. */
function VerifiedNote({
  particular,
  unverified,
  verifications,
}: {
  particular: string;
  unverified: string[];
  verifications: Verification[];
}) {
  if (unverified.includes(particular)) {
    return <span className="block text-xs text-status-attention-foreground">Not verified</span>;
  }
  const newest = newestCovering(verifications, particular);
  if (!newest) {
    return null;
  }
  return (
    <span className="block text-xs text-muted-foreground">
      verified by {newest.verifiedBy.name} on {newest.verifiedOn}
    </span>
  );
}

/** An address in one line: its lines and the name of its country, with a comma between them. */
export function addressText(address: Pick<Address, "lines" | "countryName">): string {
  return [...address.lines, address.countryName].join(", ");
}

/** due-diligence-enhanced R25: line for line, character for character, and the country. */
function sameAddress(kept: Address | null, now: Address | null) {
  return (
    kept !== null &&
    now !== null &&
    kept.country === now.country &&
    kept.lines.length === now.lines.length &&
    kept.lines.every((line, index) => line === now.lines[index])
  );
}

/** What a verification kept of an address or of a source, and whether it equals what the record holds now. */
function keptEquals(item: Verification, particular: string, now: { address?: Address | null; text?: string | null }) {
  switch (particular) {
    case "Address":
      return sameAddress(item.verified.address, now.address ?? null);
    case "SourceOfWealth":
      return item.verified.sourceOfWealth !== null && item.verified.sourceOfWealth === now.text;
    case "SourceOfFunds":
      return item.verified.sourceOfFunds !== null && item.verified.sourceOfFunds === now.text;
    // due-diligence-entities R29: the cover of a structure or an authority ends with a change of one letter.
    case "Structure":
      return typeof item.verified.structure === "string" && item.verified.structure === now.text;
    case "Authority":
      return typeof item.verified.authority === "string" && item.verified.authority === now.text;
    default:
      return false;
  }
}

/**
 * adviser-portal-due-diligence-enhanced "Relationship" (point 9): beside the address and each source, "Not verified"
 * when `unverified` names it; otherwise the person and the day of the newest verification in force that names it in
 * `verifies` and kept what the record holds now; otherwise nothing. `unverified` names only what the level asks for, so the page
 * compares.
 */
export function ComparedNote({
  particular,
  unverified,
  verifications,
  now,
}: {
  particular: string;
  unverified: string[];
  verifications: Verification[];
  now: { address?: Address | null; text?: string | null };
}) {
  if (unverified.includes(particular)) {
    return <span className="block text-xs text-status-attention-foreground">Not verified</span>;
  }
  const newest = newestCovering(
    verifications.filter((item) => keptEquals(item, particular, now)),
    particular,
  );
  if (!newest) {
    return null;
  }
  return (
    <span className="block text-xs text-muted-foreground">
      verified by {newest.verifiedBy.name} on {newest.verifiedOn}
    </span>
  );
}

const notProvided = "Not provided";

/**
 * Text written by a person, which wraps between words: DetailItem breaks anywhere, for ids and numbers, and a source
 * or a reason broken in the middle of a word is hard to read.
 */
function Prose({ children }: { children: ReactNode }) {
  return <span className="block [word-break:normal] break-words">{children}</span>;
}

/**
 * The block Particulars of one party. With `verification`, each of the name and the date of birth has the line of
 * the newest verification in force that covers it, or "Not verified". With no `holderKind`, as on the page of a related
 * party, the kind of holder is not shown.
 */
export function ParticularsBlock({
  holderKind,
  person,
  verification,
  after,
}: {
  holderKind?: string | null;
  person: Person;
  verification?: { unverified: string[]; verifications: Verification[] };
  /** A line under the particulars, in the section (adviser-portal-due-diligence-identity-checks IC14). */
  after?: ReactNode;
}) {
  const name = legalName(person);
  return (
    <Section title="Particulars">
      <Card>
        <CardContent>
          <DetailGrid>
            {holderKind !== undefined ? (
              <DetailItem label="Kind of holder">{holderKind ? holderKindLabel(holderKind) : notProvided}</DetailItem>
            ) : null}
            <DetailItem label="Legal name">
              {name || notProvided}
              {verification ? <VerifiedNote particular="Name" {...verification} /> : null}
            </DetailItem>
            <DetailItem label="Date of birth">
              {person.dateOfBirth ?? notProvided}
              {verification ? <VerifiedNote particular="DateOfBirth" {...verification} /> : null}
            </DetailItem>
            <DetailItem label="Address">
              {person.address ? (
                <>
                  {person.address.lines.map((line, index) => (
                    <span key={index} className="block">
                      {line}
                    </span>
                  ))}
                  <span className="block">{person.address.countryName}</span>
                </>
              ) : (
                notProvided
              )}
              {verification ? (
                <ComparedNote particular="Address" {...verification} now={{ address: person.address }} />
              ) : null}
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      {after}
    </Section>
  );
}

/** The lines of an address and the name of its country, one a line. */
function AddressLines({ address }: { address: Address | null }) {
  if (!address) {
    return <>{notProvided}</>;
  }
  return (
    <>
      {address.lines.map((line, index) => (
        <span key={index} className="block">
          {line}
        </span>
      ))}
      <span className="block">{address.countryName}</span>
    </>
  );
}

/**
 * adviser-portal-due-diligence-entities "Particulars": the Customer party of a company or a trust, or a related entity.
 * With `verification`, the legal name, the structure and the address each have the line of their verification; for
 * the Customer party of a trust, `holderKind` `Trust`, the classes of beneficiaries and the charitable objects follow.
 */
export function EntityParticularsBlock({
  holderKind,
  entity,
  verification,
  title = "Particulars",
  after,
}: {
  holderKind?: string | null;
  entity: Entity;
  verification?: { unverified: string[]; verifications: Verification[] };
  title?: string;
  /** A line under the particulars, in the section (adviser-portal-due-diligence-identity-checks IC14). */
  after?: ReactNode;
}) {
  return (
    <Section title={title}>
      <Card>
        <CardContent>
          <DetailGrid>
            {holderKind !== undefined ? (
              <DetailItem label="Kind of holder">{holderKind ? holderKindLabel(holderKind) : notProvided}</DetailItem>
            ) : null}
            <DetailItem label="Legal name">
              <Prose>{entity.legalName ?? notProvided}</Prose>
              {verification ? <VerifiedNote particular="Name" {...verification} /> : null}
            </DetailItem>
            <DetailItem label="Legal form">
              <Prose>{entity.legalForm ?? notProvided}</Prose>
            </DetailItem>
            <DetailItem label="Formed under the law of">{entity.countryName ?? entity.country ?? notProvided}</DetailItem>
            <DetailItem label="Registration number">{entity.registrationNumber ?? notProvided}</DetailItem>
            <DetailItem label="Formed on">{entity.formedOn ?? notProvided}</DetailItem>
            <DetailItem label="Registered office or address">
              <AddressLines address={entity.address} />
              {verification ? <ComparedNote particular="Address" {...verification} now={{ address: entity.address }} /> : null}
            </DetailItem>
            <DetailItem label="Ownership and control structure">
              <Prose>{entity.structure ?? notProvided}</Prose>
              {verification ? <ComparedNote particular="Structure" {...verification} now={{ text: entity.structure }} /> : null}
            </DetailItem>
            {holderKind === "Trust" ? (
              <>
                <DetailItem label="Classes of beneficiaries">
                  <Prose>{entity.beneficiaryClasses ?? notProvided}</Prose>
                </DetailItem>
                <DetailItem label="Charitable objects">
                  <Prose>{entity.charitableObjects ?? notProvided}</Prose>
                </DetailItem>
              </>
            ) : null}
          </DetailGrid>
        </CardContent>
      </Card>
      {after}
    </Section>
  );
}

/** With `verification`, each source has the line of ComparedNote. */
export function RelationshipBlock({
  relationship,
  verification,
}: {
  relationship: Relationship;
  verification?: { unverified: string[]; verifications: Verification[] };
}) {
  const currencies = useGetCurrenciesQuery();
  const deposits = relationship.expectedDeposits;
  const places = currencies.data?.find((currency) => currency.code === deposits?.currency)?.decimalPlaces;
  return (
    <Section title="Relationship">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Purpose">
              <Prose>{relationship.purpose ?? notProvided}</Prose>
            </DetailItem>
            <DetailItem label="Source of funds">
              <Prose>{relationship.sourceOfFunds ?? notProvided}</Prose>
              {verification ? (
                <ComparedNote particular="SourceOfFunds" {...verification} now={{ text: relationship.sourceOfFunds }} />
              ) : null}
            </DetailItem>
            <DetailItem label="Source of wealth">
              <Prose>{relationship.sourceOfWealth ?? notProvided}</Prose>
              {verification ? (
                <ComparedNote particular="SourceOfWealth" {...verification} now={{ text: relationship.sourceOfWealth }} />
              ) : null}
            </DetailItem>
            <DetailItem label="Expected deposits in a year">
              {deposits ? formatMoney(deposits.amount, deposits.currency, places) : notProvided}
            </DetailItem>
            <DetailItem label="Expected activity">
              <Prose>{relationship.expectedActivity ?? notProvided}</Prose>
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

/** Lines of text, one for each item. */
function Lines({ items }: { items: string[] }) {
  return (
    <>
      {items.map((item) => (
        <Prose key={item}>{item}</Prose>
      ))}
    </>
  );
}

/**
 * adviser-portal-due-diligence-enhanced "Level of due diligence": the level and the enhanced part of a submission, and
 * the indicators of the read when `indicators` is given. With no `level` (a Customer with no record) only the
 * indicators are shown, and nothing when the list is empty.
 */
export function LevelBlock({
  level,
  enhanced,
  indicators,
}: {
  level: string | null;
  enhanced: Enhanced | null;
  indicators?: string[];
}) {
  if (level === null && (indicators === undefined || indicators.length === 0)) {
    return null;
  }
  return (
    <Section title="Level of due diligence">
      <Card>
        <CardContent>
          <DetailGrid>
            {level !== null ? <DetailItem label="Level">{levelLabel(level)}</DetailItem> : null}
            {level !== null && enhanced ? (
              <>
                <DetailItem label="Circumstances">
                  <Lines items={enhanced.circumstances.map(circumstanceLabel)} />
                </DetailItem>
                <DetailItem label="Why it applies">
                  <Prose>{enhanced.reason}</Prose>
                </DetailItem>
                <DetailItem label="The firm examines">
                  <Lines items={enhanced.examines.map(examinedLabel)} />
                </DetailItem>
                {enhanced.riskMitigated ? (
                  // adviser-portal-due-diligence-entities "Level of due diligence" (due-diligence-entities R27).
                  <DetailItem label="Satisfied without verification">
                    <Prose>{enhanced.riskMitigated}</Prose>
                    <Prose>
                      <span className="text-muted-foreground">
                        The record asks for no verification of an address or of a source while this stands.
                      </span>
                    </Prose>
                  </DetailItem>
                ) : null}
              </>
            ) : null}
            {indicators !== undefined ? (
              <DetailItem label="The platform holds">
                {indicators.length === 0 ? (
                  "Nothing that the platform looks at."
                ) : (
                  <>
                    {indicators.map((name) => (
                      <span key={name} className="block">
                        <Prose>{indicatorLabel(name)}</Prose>
                        {name === "PoliticallyExposedPersonMatch" ? (
                          // adviser-portal-due-diligence-screening "Level of due diligence" (due-diligence-screening R38).
                          <Prose>
                            This one is more than a fact to look at: the record is approved only at the enhanced level with
                            the circumstance of a politically exposed person.
                          </Prose>
                        ) : null}
                      </span>
                    ))}
                    <span className="block text-muted-foreground">These are facts, not a decision.</span>
                  </>
                )}
              </DetailItem>
            ) : null}
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

function verificationState(item: Verification) {
  if (item.withdrawn) {
    return `Withdrawn by ${item.withdrawn.by.name} on ${formatInstant(item.withdrawn.at)}: ${item.withdrawn.reason}`;
  }
  return item.matchesParticulars ? "In force" : "In force, for particulars that were changed since";
}

/** The verifications table of "Verifications"; `action` draws the last cell of a row. */
export function VerificationsTable({
  customerId,
  verifications,
  documents,
  action,
  checks = [],
  completeHref,
  receiptHref,
}: {
  customerId: string;
  verifications: Verification[];
  documents: IdentityDocument[];
  action?: (verification: Verification) => ReactNode;
  /** adviser-portal-due-diligence-identity-checks IC11: the checks of the party, for the lines under a verification. */
  checks?: IdentityCheck[];
  /** Where "Complete the link" of an open link goes; a page with no action passes none. */
  completeHref?: (verification: Verification) => string;
  /** adviser-portal-due-diligence-reliance: where "Record the receipt" goes; a page with no action passes none. */
  receiptHref?: (verification: Verification) => string;
}) {
  if (verifications.length === 0) {
    return <Muted>No verification recorded.</Muted>;
  }
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Verified</TableHead>
              <TableHead>Method</TableHead>
              <TableHead>Documents</TableHead>
              <TableHead>On</TableHead>
              <TableHead>By</TableHead>
              <TableHead>State</TableHead>
              {action ? (
                <TableHead>
                  <span className="sr-only">Actions</span>
                </TableHead>
              ) : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {verifications.flatMap((item) => {
              const rows = [
                <TableRow key={item.id}>
                  <TableCell className="min-w-64 whitespace-normal">
                    {item.verifies.includes("Name") ? (
                      <span className="block">
                        Name:{" "}
                        {item.verified.legalName
                          ? [item.verified.legalName, item.verified.registrationNumber].filter((part) => part).join(", ")
                          : legalName(item.verified)}
                      </span>
                    ) : null}
                    {item.verifies.includes("DateOfBirth") ? (
                      <span className="block">Date of birth: {item.verified.dateOfBirth}</span>
                    ) : null}
                    {item.verifies.includes("Address") && item.verified.address ? (
                      <span className="block">
                        Address:{" "}
                        {item.verified.address.lines.map((line, index) => (
                          <span key={index} className="block">
                            {line}
                          </span>
                        ))}
                        <span className="block">{item.verified.address.countryName}</span>
                      </span>
                    ) : null}
                    {item.verifies.includes("Structure") ? (
                      // adviser-portal-due-diligence-entities "A verification": what a verification of a structure kept.
                      <span className="block">
                        <span className="block">
                          Structure:{" "}
                          {[item.verified.legalForm, item.verified.countryName, item.verified.formedOn ? `formed on ${item.verified.formedOn}` : null]
                            .filter((part) => part)
                            .join(", ")}
                        </span>
                        {item.verified.structure ? <span className="block text-xs text-muted-foreground">{item.verified.structure}</span> : null}
                      </span>
                    ) : null}
                    {item.verifies.includes("Authority") ? <span className="block">Authority: {item.verified.authority}</span> : null}
                    {item.verifies.includes("SourceOfWealth") ? (
                      <span className="block">Source of wealth: {item.verified.sourceOfWealth}</span>
                    ) : null}
                    {item.verifies.includes("SourceOfFunds") ? (
                      <span className="block">Source of funds: {item.verified.sourceOfFunds}</span>
                    ) : null}
                  </TableCell>
                  <TableCell>
                    <span className="block">{methodLabel(item.method)}</span>
                    {item.method === "Electronic" && item.source ? (
                      <span className="block text-xs text-muted-foreground">
                        {[item.source, item.sourceReference].filter((part) => part).join(", ")}
                      </span>
                    ) : null}
                  </TableCell>
                  <TableCell>
                    {item.documents.map((documentId) => {
                      const document = documents.find((candidate) => candidate.id === documentId);
                      return document ? (
                        <Link key={documentId} to={documentRoute(customerId, documentId)} className={`block ${recordLinkClass}`}>
                          {documentTypeLabel(document.type)}
                        </Link>
                      ) : null;
                    })}
                  </TableCell>
                  <TableCell>{item.verifiedOn}</TableCell>
                  <TableCell>
                    <span className="block">{item.verifiedBy.name}</span>
                    <span className="block text-xs text-muted-foreground">recorded {formatInstant(item.recordedAt)}</span>
                  </TableCell>
                  <TableCell className="min-w-48 whitespace-normal">{verificationState(item)}</TableCell>
                  {action ? <TableCell>{action(item)}</TableCell> : null}
                </TableRow>,
              ];
              if ((item.identityChecks?.length ?? 0) > 0 || item.link) {
                rows.push(
                  <TableRow key={`${item.id}-link`}>
                    <TableCell colSpan={action ? 7 : 6} className="whitespace-normal">
                      <VerificationLinkLines verification={item} checks={checks} completeHref={completeHref?.(item)} />
                    </TableCell>
                  </TableRow>,
                );
              }
              if (item.method === "Reliance" && item.reliance) {
                rows.push(
                  <TableRow key={`${item.id}-reliance`}>
                    <TableCell colSpan={action ? 7 : 6} className="whitespace-normal">
                      <RelianceLines
                        customerId={customerId}
                        verification={item}
                        documents={documents}
                        documentHref={(documentId) => documentRoute(customerId, documentId)}
                        receiptHref={receiptHref?.(item)}
                      />
                    </TableCell>
                  </TableRow>,
                );
              }
              if (item.note) {
                rows.push(
                  <TableRow key={`${item.id}-note`}>
                    <TableCell colSpan={action ? 7 : 6} className="text-xs whitespace-normal text-muted-foreground">
                      {item.note}
                    </TableCell>
                  </TableRow>,
                );
              }
              return rows;
            })}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
