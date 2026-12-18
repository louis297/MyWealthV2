import { useState, type ReactNode } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Muted, Page, PageHeading, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { useGetRelianceArrangementQuery, type RelianceArrangement } from "@/features/reliance/relianceApi";
import { arrangementStatus, basisLabel, directionLabel, inUseLines, namesNoCustomer } from "@/features/reliance/relianceLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** The actions of an arrangement in force, for a holder of the compliance permissions. */
function Actions({ arrangement, endDialog }: { arrangement: RelianceArrangement; endDialog?: (close: () => void) => ReactNode }) {
  const [ending, setEnding] = useState(false);
  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        <Link to={`/reliance-arrangements/${arrangement.id}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
          Edit
        </Link>
        <Button type="button" variant="outline" size="sm" onClick={() => setEnding(true)}>
          End the arrangement
        </Button>
      </div>
      {ending && endDialog ? endDialog(() => setEnding(false)) : null}
    </>
  );
}

/**
 * adviser-portal-due-diligence-reliance "One arrangement": its fields, what it is in use for, its end, and for a
 * holder of the compliance permissions "Edit" and "End the arrangement" while it is in force.
 */
export function RelianceArrangementPage() {
  const { id = "" } = useParams();
  const holder = useAppSelector((state) => holdsCompliancePermissions(state.session.currentUser));
  const read = useGetRelianceArrangementQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  if (read.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!read.data) {
    return <Muted>Loading…</Muted>;
  }
  const data = read.data;
  const word = arrangementStatus(data.status);
  return (
    <Page>
      <PageHeading
        title={data.firmName}
        description={<StatusBadge status={word.word} tone={word.tone} />}
        actions={holder && data.status === "InForce" ? <Actions arrangement={data} /> : null}
      />
      <Section title="The arrangement">
        <Card>
          <CardContent className="flex flex-col gap-4">
            <DetailGrid>
              <DetailItem label="Country">{data.countryName}</DetailItem>
              <DetailItem label="Registration">{data.registration ?? "None"}</DetailItem>
              <DetailItem label="Direction">{directionLabel(data.direction)}</DetailItem>
              <DetailItem label="Basis">{basisLabel(data.basis)}</DetailItem>
              <DetailItem label="Agreed on">{data.agreedOn}</DetailItem>
            </DetailGrid>
            {data.note ? <p className="text-sm whitespace-pre-line break-words">{data.note}</p> : null}
            <p className="text-sm text-muted-foreground">{`Recorded by ${data.createdBy.name} on ${formatInstant(data.createdAt)}`}</p>
          </CardContent>
        </Card>
      </Section>
      <Section title="In use">
        <Card>
          <CardContent className="flex flex-col gap-1 text-sm">
            {inUseLines(data).map((line) => (
              <p key={line}>{line}</p>
            ))}
            <p className="text-muted-foreground">{namesNoCustomer}</p>
          </CardContent>
        </Card>
      </Section>
      {data.ended ? (
        <Section title="The end">
          <Card>
            <CardContent className="flex flex-col gap-1 text-sm">
              <p className="font-medium">{`Ended on ${data.ended.on}`}</p>
              <p>{`by ${data.ended.by.name} on ${formatInstant(data.ended.at)}`}</p>
              <p className="whitespace-pre-line break-words">{data.ended.note}</p>
            </CardContent>
          </Card>
        </Section>
      ) : null}
    </Page>
  );
}
