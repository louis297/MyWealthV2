import { Link, useLocation } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { AdviserStatementLines, adviserStatementRoute } from "@/features/disclosure/AdviserStatementParts";
import { type AdviserStatement, useGetAdviserStatementQuery } from "@/features/disclosure/disclosureApi";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** What the form hands to this page after its write: the number of the new version. */
export type StatementWritten = { statementVersion: number };

function Body({ statement, name }: { statement: AdviserStatement; name: string }) {
  const asks = useAppSelector((state) => state.session.tenant?.disclosure?.adviceNeedsDisclosure ?? false);
  const { adviser, versions } = statement;
  if (statement.version === 0) {
    return (
      <>
        <p className="text-sm">{`No statement written. Your firm states nothing about ${name} for its disclosure.`}</p>
        {asks ? (
          <p className="text-sm">
            {`Your firm gives advice only after its disclosure. No advice record can be given to a customer of ${name} until a statement is written.`}
          </p>
        ) : null}
      </>
    );
  }
  return (
    <>
      <AdviserStatementLines statement={statement} />
      {versions.length > 1 ? (
        <div className="flex flex-col gap-1">
          <h3 className="text-sm font-medium">Versions</h3>
          <ul className="flex flex-col gap-1 text-sm">
            {versions.map((line) => (
              <li key={line.version}>
                <Link to={adviserStatementRoute(adviser.id, `versions/${line.version}`)} className={recordLinkClass}>
                  {`Version ${line.version}, written ${formatInstant(line.writtenAt)}`}
                </Link>
                {line.material ? ". A material change." : ". Not a material change."}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </>
  );
}

/** adviser-portal-disclosure "On the page of an Adviser" (DS6, DS7): what the firm states about the person, for a TenantAdmin. */
export function AdviserStatementSection({ adviser }: { adviser: { id: string; name: string } }) {
  const location = useLocation();
  const written = (location.state as StatementWritten | null)?.statementVersion;
  const read = useGetAdviserStatementQuery({ adviserId: adviser.id }, { refetchOnMountOrArgChange: true });
  const statement = read.data;

  if (!statement) {
    return (
      <Section title="Adviser statement">
        <Muted>{read.isError ? "The adviser statement could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  return (
    <Section
      title="Adviser statement"
      actions={
        <Link to={adviserStatementRoute(adviser.id, "new")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
          {statement.version === 0 ? "Write a statement" : "Write a new version"}
        </Link>
      }
    >
      {written ? <p role="status" className="text-sm">{`Version ${written} is now the statement about ${adviser.name}.`}</p> : null}
      <Card>
        <CardContent className="flex flex-col gap-4">
          <Body statement={statement} name={adviser.name} />
        </CardContent>
      </Card>
      <Muted>A customer who is given this statement reads it. It says what your firm states. The platform looks nothing up.</Muted>
    </Section>
  );
}
