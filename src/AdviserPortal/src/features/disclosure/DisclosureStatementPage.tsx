import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type DisclosureStatement,
  type FeeRates,
  type StatementVersionLine,
  useGetDisclosureStatementQuery,
} from "@/features/disclosure/disclosureApi";
import { sectionsInLine } from "@/features/disclosure/disclosureLabels";
import { FeeRatesTables, StatementSections, VersionLines } from "@/features/disclosure/disclosureParts";
import { canAccessFees } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";

/** Under the text of "Fees": the rates of today, which are no part of a version (advice-disclosure R12). */
function FeesOfToday({ schedules }: { schedules: FeeRates[] }) {
  const mayOpenFees = canAccessFees(useAppSelector((state) => state.session.currentUser?.role));
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm font-medium">Advisory fee schedules today</p>
      {schedules.length === 0 ? <p className="text-sm">Your firm has no advisory fee schedule today.</p> : <FeeRatesTables schedules={schedules} />}
      <Muted>
        The rates are read from your firm's fee schedules. A customer who is given this section is shown the rates of that day.
      </Muted>
      {mayOpenFees ? (
        <p className="text-sm">
          <Link to="/fees/advisory" className={recordLinkClass}>
            Advisory fees
          </Link>
        </p>
      ) : null}
    </div>
  );
}

function Versions({ versions }: { versions: StatementVersionLine[] }) {
  return (
    <Section title="Versions">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Versions">
            <TableHeader>
              <TableRow>
                {["Version", "Written", "Changed materially", "What it changed"].map((column) => (
                  <TableHead key={column}>{column}</TableHead>
                ))}
              </TableRow>
            </TableHeader>
            <TableBody>
              {versions.map((line) => (
                <TableRow key={line.version}>
                  <TableCell>
                    <Link to={`/disclosure-statement/versions/${line.version}`} className={recordLinkClass}>
                      {`Version ${line.version}`}
                    </Link>
                  </TableCell>
                  <TableCell>{formatInstant(line.writtenAt)}</TableCell>
                  <TableCell className="min-w-48 whitespace-normal">
                    {line.materialChanges.length === 0 ? "Nothing" : sectionsInLine(line.materialChanges)}
                  </TableCell>
                  <TableCell className="min-w-48 max-w-xl break-words whitespace-pre-line">{line.changeNote ?? "—"}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}

function Statement({ statement }: { statement: DisclosureStatement }) {
  if (statement.version === 0) {
    return (
      <p className="max-w-prose text-sm">
        Your firm has no disclosure statement yet. It is written with the platform team, in your firm's own words. Until then
        there is nothing to record as given.
      </p>
    );
  }
  return (
    <>
      <VersionLines version={statement} />
      <StatementSections
        version={statement}
        under={(section) => (section.section === "Fees" ? <FeesOfToday schedules={statement.advisoryFeeSchedules} /> : null)}
      />
      <Versions versions={statement.versions} />
      <Muted>A new version is written with the platform team.</Muted>
    </>
  );
}

/** adviser-portal-disclosure "The firm's disclosure statement" (DS2 to DS4): read only, for every role. */
export function DisclosureStatementPage() {
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId) ?? "";
  const read = useGetDisclosureStatementQuery({ tenantId }, { skip: !tenantId, refetchOnMountOrArgChange: true });
  return (
    <Page>
      <PageHeading
        title="Disclosure statement"
        description="Your firm's own words about itself and its advice. You give them to a customer, and then you record on the customer's Advice tab that you did. The platform sends a customer nothing."
      />
      {read.data ? <Statement statement={read.data} /> : <Muted>{read.isError ? "The disclosure statement could not be read." : "Loading…"}</Muted>}
    </Page>
  );
}
