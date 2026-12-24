import { DetailGrid, DetailItem, Muted } from "@/components/portal";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Prose } from "@/features/advice/adviceParts";
import { type MyAdviserStatement as Statement, useGetMyAdviserStatementQuery } from "@/features/disclosure/disclosureApi";
import { formatInstant } from "@/shared/time/instant";

function Lines({ statement }: { statement: Statement }) {
  if (statement.version === 0) {
    return <p className="text-sm">Your firm has written no statement about you.</p>;
  }
  return (
    <>
      <p className="text-sm">
        {statement.financialAdviser
          ? "You are a financial adviser and give advice on behalf of your firm."
          : "Your firm states that you are not a financial adviser who gives advice on its behalf."}
      </p>
      {statement.reliability === null ? (
        <p className="text-sm">Your firm states no reliability event for you.</p>
      ) : (
        <DetailGrid>
          <DetailItem label="Reliability events">
            <Prose>{statement.reliability}</Prose>
          </DetailItem>
        </DetailGrid>
      )}
      <p className="text-xs text-muted-foreground">{`Version ${statement.version}, written ${formatInstant(statement.writtenAt ?? "")}`}</p>
    </>
  );
}

/** adviser-portal-disclosure "On Profile" (DS11): what an Adviser's own customers read about them. Read only. */
export function MyAdviserStatement() {
  const read = useGetMyAdviserStatementQuery(undefined, { refetchOnMountOrArgChange: true });
  return (
    <Card>
      <CardHeader>
        <CardTitle>What your firm states about you</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {read.data ? <Lines statement={read.data} /> : <Muted>{read.isError ? "The statement could not be read." : "Loading…"}</Muted>}
        <Muted>
          A TenantAdmin of your firm writes this, and your customers read it when you give it to them. Tell a TenantAdmin when
          it is wrong.
        </Muted>
      </CardContent>
    </Card>
  );
}
