import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { adviceRoute, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { channelLabel } from "@/features/advice/adviceRecordLabels";
import { StatementValues } from "@/features/disclosure/AdviserStatementParts";
import { DisclosureSummary, disclosureRoute, whatTheCountMeans } from "@/features/disclosure/customerDisclosureParts";
import {
  type AdviserDisclosure,
  type CustomerDisclosures,
  type DisclosureLineRow,
  type SectionDisclosure,
  useGetCustomerDisclosuresQuery,
} from "@/features/disclosure/disclosureApi";
import { allSections, byStage, sectionLabel, sectionsInLine, stageLabel, stateLabel } from "@/features/disclosure/disclosureLabels";
import { roles } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

const wide = "min-w-48 max-w-md whitespace-normal break-words";

/** What changed in a section after the Customer was given it, and on the fees whether a new schedule took effect (R28). */
function ChangedSince({ entry }: { entry: SectionDisclosure }) {
  return (
    <div className="flex flex-col gap-1">
      {entry.changes.length === 0 ? <p>—</p> : null}
      {entry.changes.map((change) => {
        const written = `Version ${change.version}, written ${formatInstant(change.writtenAt)}`;
        return (
          <p key={change.version} className="whitespace-pre-line">
            {change.changeNote ? `${written}: ${change.changeNote}` : `${written}. No note.`}
          </p>
        );
      })}
      {entry.feeScheduleChangedOn ? (
        <p>
          {`A new advisory fee schedule took effect on ${entry.feeScheduleChangedOn}, after the customer was given this section. The state does not change by it: your firm writes a new version when it holds that the change is material.`}
        </p>
      ) : null}
    </div>
  );
}

function StatementTable({ customerId, sections }: { customerId: string; sections: SectionDisclosure[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Your firm's statement">
          <TableHeader>
            <TableRow>
              <TableHead>Section</TableHead>
              <TableHead>State</TableHead>
              <TableHead>Given</TableHead>
              <TableHead>Changed since</TableHead>
            </TableRow>
          </TableHeader>
          {byStage(sections).map(({ stage, entries }) => (
            <TableBody key={stage}>
              <TableRow className="bg-muted/40">
                <TableHead scope="rowgroup" colSpan={4}>
                  {stageLabel(stage)}
                </TableHead>
              </TableRow>
              {entries.map((entry) => (
                <TableRow key={entry.section}>
                  <TableCell className="align-top">{sectionLabel(entry.section)}</TableCell>
                  <TableCell className="align-top">{stateLabel(entry.state)}</TableCell>
                  <TableCell className="align-top">
                    {entry.given ? (
                      <Link to={disclosureRoute(customerId, `/${entry.given.lineId}`)} className={recordLinkClass}>
                        {`${entry.given.givenOn}, version ${entry.given.statementVersion}`}
                      </Link>
                    ) : (
                      "—"
                    )}
                  </TableCell>
                  <TableCell className={cn(wide, "align-top")}>
                    <ChangedSince entry={entry} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          ))}
        </Table>
      </CardContent>
    </Card>
  );
}

/** What the Customer was given of the firm's statement (DS14, DS15). */
function FirmStatement({ customerId, read }: { customerId: string; read: CustomerDisclosures }) {
  const listed = new Set(read.sections.map((entry) => entry.section));
  const withoutText = allSections.filter((section) => !listed.has(section));
  const written = read.statementVersion > 0;
  return (
    <Section
      title={
        <Link to="/disclosure-statement" className="underline-offset-4 hover:underline">
          {written ? `Your firm's statement, version ${read.statementVersion}` : "Your firm's statement"}
        </Link>
      }
    >
      {written ? <StatementTable customerId={customerId} sections={read.sections} /> : <Muted>Your firm has no disclosure statement yet.</Muted>}
      {written && withoutText.length > 0 ? (
        <Muted>{`Not listed, because your firm's statement has no text for them: ${sectionsInLine(withoutText)}.`}</Muted>
      ) : null}
    </Section>
  );
}

/** The statement about the Adviser the Customer is assigned to now (DS16). */
function AdviserStatementBlock({ customerId, adviser }: { customerId: string; adviser: AdviserDisclosure }) {
  const mayWriteStatement = useAppSelector((state) => state.session.currentUser?.role) === roles.tenantAdmin;
  const { person, given } = adviser;
  return (
    <Section title="The statement about the customer's adviser">
      <Card>
        <CardContent className="flex flex-col gap-3 text-sm">
          <p className="font-medium">{`${person.name}: ${stateLabel(adviser.state)}`}</p>
          {given ? (
            <p>
              <Link to={disclosureRoute(customerId, `/${given.lineId}`)} className={recordLinkClass}>
                {`Given on ${given.givenOn}, version ${given.adviserVersion}`}
              </Link>
            </p>
          ) : null}
          {adviser.state === "NoStatement" ? (
            <div className="flex flex-wrap gap-x-3">
              <p>{`Your firm has written no statement about ${person.name}.`}</p>
              {mayWriteStatement ? (
                <Link to={`/advisers/${person.id}`} className={recordLinkClass}>
                  Write it
                </Link>
              ) : (
                <p>A TenantAdmin of your firm writes it.</p>
              )}
            </div>
          ) : (
            <>
              <StatementValues name={person.name} values={adviser} />
              <p className="text-xs text-muted-foreground">
                {`Version ${adviser.version}, last changed materially in version ${adviser.changedIn}`}
              </p>
            </>
          )}
        </CardContent>
      </Card>
      <Muted>This is the adviser the customer is assigned to now. A line that names another adviser does not count here.</Muted>
    </Section>
  );
}

function LineRow({ customerId, line }: { customerId: string; line: DisclosureLineRow }) {
  return (
    <TableRow className={line.withdrawn ? "text-muted-foreground" : undefined}>
      <TableCell>
        <Link to={disclosureRoute(customerId, `/${line.id}`)} className={recordLinkClass}>
          {line.givenOn}
        </Link>
      </TableCell>
      <TableCell>{`${channelLabel(line.channel)}, ${line.inWriting ? "in writing" : "not in writing"}`}</TableCell>
      <TableCell className={wide}>
        {line.sections.length > 0 ? <p>{`${sectionsInLine(line.sections)} (version ${line.statementVersion})`}</p> : null}
        {line.adviser ? <p>{`The statement about ${line.adviser.name}, version ${line.adviser.version}`}</p> : null}
      </TableCell>
      <TableCell>{line.acknowledgedOn ?? "—"}</TableCell>
      <TableCell>{`${formatInstant(line.recordedAt)} by ${line.recordedBy.name}`}</TableCell>
      <TableCell>{line.withdrawn ? "Withdrawn" : null}</TableCell>
    </TableRow>
  );
}

/** Every line, the latest day first, with what a person took back in muted text (DS17). */
function Lines({ customerId, lines }: { customerId: string; lines: DisclosureLineRow[] }) {
  const mayWrite = useMayWriteAdvice();
  return (
    <Section
      title="Disclosure lines"
      actions={
        mayWrite ? (
          <Link to={disclosureRoute(customerId, "/new")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            Record a disclosure
          </Link>
        ) : null
      }
    >
      {lines.length === 0 ? (
        <Muted>No disclosure line yet.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Disclosure lines">
              <TableHeader>
                <TableRow>
                  <TableHead>Given on</TableHead>
                  <TableHead>How</TableHead>
                  <TableHead>What</TableHead>
                  <TableHead>Acknowledged</TableHead>
                  <TableHead>Recorded</TableHead>
                  <TableHead>Status</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {lines.map((line) => (
                  <LineRow key={line.id} customerId={customerId} line={line} />
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}

/** adviser-portal-disclosure "The page of a Customer's disclosure" (DS14 to DS17), from the one read of the section. */
export function CustomerDisclosurePage() {
  const { id = "" } = useParams();
  const { data: read, isError } = useGetCustomerDisclosuresQuery({ customerId: id }, { skip: !id, refetchOnMountOrArgChange: true });
  if (!read) {
    return <Muted>{isError ? "The disclosure of this customer could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Section title="Summary">
        <Card>
          <CardContent>
            <DisclosureSummary read={read} />
          </CardContent>
        </Card>
        <Muted>{whatTheCountMeans}</Muted>
      </Section>
      <FirmStatement customerId={id} read={read} />
      <AdviserStatementBlock customerId={id} adviser={read.adviser} />
      <Lines customerId={id} lines={read.lines} />
      <p className="text-sm">
        <Link to={adviceRoute(id)} className={recordLinkClass}>
          Back to Advice
        </Link>
      </p>
    </div>
  );
}
