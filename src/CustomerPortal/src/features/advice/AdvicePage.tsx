import type { ReactNode } from "react";
import { Link } from "react-router";
import { Muted, Page, PageHeading, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import {
  type MyAdviceLine,
  type MyRiskProfile,
  useGetMyAdviceRecordsQuery,
  useGetMyFactFindQuery,
  useGetMyRiskProfileQuery,
} from "@/features/advice/adviceApi";
import { outcomeSentence } from "@/features/advice/adviceLabels";
import { adviceLinkClass, DepartureLines, Prose, WhatYouToldUs } from "@/features/advice/adviceParts";
import { formatInstant } from "@/shared/time/instant";

/** A section of the page. A read that failed says so in its own section, and the others stay. */
function AdviceSection<T>({
  title,
  read,
  children,
}: {
  title: string;
  read: { data?: T; isError: boolean };
  children: (data: T) => ReactNode;
}) {
  return (
    <Section title={title}>
      <Card>
        <CardContent className="flex flex-col gap-5">
          {read.isError ? <Muted>This could not be read.</Muted> : read.data ? children(read.data) : <Muted>Loading…</Muted>}
        </CardContent>
      </Card>
    </Section>
  );
}

function RiskProfile({ read }: { read: MyRiskProfile }) {
  const { current } = read;
  const earlier = read.assessments.filter((assessment) => !assessment.current);
  return (
    <>
      {current ? (
        <div className="flex flex-col gap-2">
          <h3 className="text-sm font-medium">{current.profile}</h3>
          {current.profileDescription ? <Prose>{current.profileDescription}</Prose> : null}
          <p className="text-sm">
            {`From the answers you gave on ${current.statedOn}. `}
            <Link to={`/advice/risk-profile/${current.id}`} className={adviceLinkClass}>
              See your answers
            </Link>
          </p>
          <DepartureLines assessment={current} />
        </div>
      ) : (
        <Muted>Your adviser has not recorded a risk profile for you yet.</Muted>
      )}
      {earlier.length > 0 ? (
        <div className="flex flex-col gap-1 text-sm">
          <p>Earlier:</p>
          <ul className="flex flex-col gap-1">
            {earlier.map((assessment) => (
              <li key={assessment.id}>
                <Link to={`/advice/risk-profile/${assessment.id}`} className={adviceLinkClass}>
                  {`${assessment.statedOn}, ${assessment.profile}`}
                </Link>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </>
  );
}

function Records({ records }: { records: MyAdviceLine[] }) {
  if (records.length === 0) {
    return <Muted>You have no recorded advice yet.</Muted>;
  }
  return (
    <ul className="flex flex-col gap-4">
      {records.map((record) => (
        <li key={record.id} className="flex flex-col gap-1 text-sm">
          <Link to={`/advice/records/${record.id}`} className={`${adviceLinkClass} break-words`}>
            {record.title}
          </Link>
          <p>{`Given on ${record.givenOn} by ${record.givenBy}`}</p>
          <p>{record.decision ? outcomeSentence(record.decision) : "No decision recorded yet."}</p>
          {record.replaced ? <p className="text-muted-foreground">Replaced by later advice</p> : null}
        </li>
      ))}
    </ul>
  );
}

/** customer-portal-advice C109 to C114: what the firm recorded for its advice to the Customer, read only. */
export function AdvicePage() {
  const factFind = useGetMyFactFindQuery();
  const riskProfile = useGetMyRiskProfileQuery();
  const records = useGetMyAdviceRecordsQuery();

  return (
    <Page>
      <PageHeading
        title="Advice"
        description="This is what your adviser's firm has recorded for its advice to you. You cannot change it here. If something is wrong or has changed, tell your adviser."
      />
      <AdviceSection title="What you told us" read={factFind}>
        {(told) =>
          told.version === null ? (
            <Muted>Your adviser has not recorded this yet.</Muted>
          ) : (
            <>
              <WhatYouToldUs told={told} />
              {told.updatedAt ? (
                <p className="text-xs text-muted-foreground">{`Last changed ${formatInstant(told.updatedAt)}`}</p>
              ) : null}
            </>
          )
        }
      </AdviceSection>
      <AdviceSection title="Your risk profile" read={riskProfile}>
        {(read) => (
          <>
            <RiskProfile read={read} />
            <Muted>
              {"A risk profile is your adviser's firm's own name for how much risk fits you. It comes from the firm's own questions."}
            </Muted>
          </>
        )}
      </AdviceSection>
      <AdviceSection title="Advice you were given" read={records}>
        {(read) => <Records records={read.items} />}
      </AdviceSection>
    </Page>
  );
}
