import type { ReactNode } from "react";
import { useParams } from "react-router";
import { Muted, Page, PageHeading, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Rates } from "@/features/accounts/AdvisoryFeeSection";
import { type FeeRatesOfDay, type MyDisclosure, useGetMyDisclosureQuery } from "@/features/advice/adviceApi";
import { channelLabel } from "@/features/advice/adviceLabels";
import { NoAnswer, Part, Prose } from "@/features/advice/adviceParts";
import { sectionHeading } from "@/features/advice/disclosureLabels";

function Block({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Section title={title}>
      <Card>
        <CardContent className="flex flex-col gap-5">{children}</CardContent>
      </Card>
    </Section>
  );
}

/** C132: the rates of the day of the line, in the words of the page of an account (C62). */
function RatesOfDay({ day, schedules }: { day: string; schedules: FeeRatesOfDay[] }) {
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm">{`The firm's advisory fee rates on ${day}`}</p>
      {schedules.map((schedule) => (
        <div key={schedule.currency} className="flex flex-col gap-1">
          <p className="text-sm font-medium">{`Accounts in ${schedule.currency}`}</p>
          <Rates rates={schedule} currency={schedule.currency} label={`Advisory fee rates of accounts in ${schedule.currency}`} />
        </div>
      ))}
      <Muted>These were the rates on that day. The rates of an account today are on the page of the account.</Muted>
    </div>
  );
}

function FirmsWords({ line }: { line: MyDisclosure }) {
  const { statement, advisoryFeeSchedules: schedules = [] } = line;
  if (!statement) {
    return null;
  }
  return (
    <Block title="The firm's words">
      <Muted>{"These are the firm's own words, as they were on that day."}</Muted>
      {statement.sections.map(({ section, text }) => (
        <Part key={section} title={sectionHeading(section)}>
          <Prose>{text}</Prose>
          {section === "Fees" && schedules.length > 0 ? <RatesOfDay day={line.givenOn} schedules={schedules} /> : null}
        </Part>
      ))}
      <Muted>{`Version ${statement.version} of the firm's statement.`}</Muted>
    </Block>
  );
}

function AdviserThen({ adviser, firm }: { adviser: NonNullable<MyDisclosure["adviser"]>; firm: string }) {
  return (
    <Block title="Your adviser">
      <div className="flex flex-col gap-2 text-sm break-words">
        <p>{`Your adviser then: ${adviser.name}.`}</p>
        {adviser.financialAdviser ? <p>{`${adviser.name} is a financial adviser and gives advice on behalf of ${firm}.`}</p> : null}
      </div>
      {adviser.reliability ? (
        <Part title={sectionHeading("Reliability")}>
          <Prose>{adviser.reliability}</Prose>
        </Part>
      ) : null}
    </Block>
  );
}

/** customer-portal-disclosure C130 to C135: one time the Customer was given something about the firm, as it was given, read only. */
export function DisclosurePage() {
  const { disclosureId = "" } = useParams();
  const { data: line, error } = useGetMyDisclosureQuery(disclosureId);
  if (!line || error) {
    return <NoAnswer error={error} />;
  }
  const how = `${line.firm} gave you this ${channelLabel(line.channel)}`;
  return (
    <Page>
      <PageHeading
        title={
          <>
            What you were given on <span className="whitespace-nowrap">{line.givenOn}</span>
          </>
        }
      />
      <div className="flex max-w-prose flex-col gap-2 text-sm break-words">
        <p>{line.inWriting ? `${how}, in writing.` : `${how}.`}</p>
        {line.inWriting ? null : (
          <p>It was told to you and not given in writing. You can read it here, and you can ask your adviser for it in writing.</p>
        )}
      </div>
      <FirmsWords line={line} />
      {line.adviser ? <AdviserThen adviser={line.adviser} firm={line.firm} /> : null}
      {line.acknowledgement ? (
        <Block title="Your acknowledgement">
          <p className="text-sm">
            {`You told the firm on ${line.acknowledgement.on}, ${channelLabel(line.acknowledgement.channel)}, that you received this.`}
          </p>
        </Block>
      ) : null}
      <Muted>
        {
          "This is a record of what your adviser's firm gave you. The firm may have changed its information since: this page shows it as you were given it. If you were not given this, or it is not what you were told, tell your adviser or the firm."
        }
      </Muted>
    </Page>
  );
}
