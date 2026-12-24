import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Part, Prose } from "@/features/advice/adviceParts";
import { channelLabel } from "@/features/advice/adviceRecordLabels";
import { StatementValues } from "@/features/disclosure/AdviserStatementParts";
import { disclosureRoute } from "@/features/disclosure/customerDisclosureParts";
import { type DisclosureLine, useGetDisclosureLineQuery } from "@/features/disclosure/disclosureApi";
import { inWritingWords, sectionLabel } from "@/features/disclosure/disclosureLabels";
import { DisclosureLineActions } from "@/features/disclosure/DisclosureLineActions";
import { FeeRatesTables } from "@/features/disclosure/disclosureParts";
import { isNotFound } from "@/features/dueDiligence/problems";
import { formatInstant } from "@/shared/time/instant";

function recorded({ recordedBy, recordedAt }: Pick<DisclosureLine, "recordedBy" | "recordedAt">) {
  return `Recorded ${formatInstant(recordedAt)} by ${recordedBy.name}`;
}

/** What the Customer was given: the texts as the versions of the line have them, and the rates of its day. */
function Given({ line }: { line: DisclosureLine }) {
  const { statement, adviser, advisoryFeeSchedules: rates } = line;
  return (
    <>
      {statement ? (
        <Card>
          <CardContent className="flex flex-col gap-4">
            <h3 className="text-sm font-semibold">{`The statement of ${line.firm}, version ${statement.version}`}</h3>
            {statement.sections.map((section) => (
              <div key={section.section} className="flex flex-col gap-2">
                <h4 className="text-sm font-medium">{sectionLabel(section.section)}</h4>
                <Prose>{section.text}</Prose>
              </div>
            ))}
          </CardContent>
        </Card>
      ) : null}
      {rates ? (
        <Card>
          <CardContent>
            <Part title={`Advisory fee rates on ${line.givenOn}`}>
              {rates.length === 0 ? <Muted>Your firm had no advisory fee schedule on that day.</Muted> : <FeeRatesTables schedules={rates} />}
            </Part>
          </CardContent>
        </Card>
      ) : null}
      {adviser ? (
        <Card>
          <CardContent>
            <Part title={`The statement about ${adviser.name}, version ${adviser.version}`}>
              <StatementValues name={adviser.name} values={adviser} />
            </Part>
          </CardContent>
        </Card>
      ) : null}
    </>
  );
}

/** What a person of the firm wrote beside it. The Customer reads none of this. */
function OnTheFile({ line }: { line: DisclosureLine }) {
  const { acknowledgement, withdrawn } = line;
  return (
    <Card>
      <CardContent className="flex flex-col gap-4 text-sm">
        {line.note ? (
          <Part title="Note">
            <Prose>{line.note}</Prose>
          </Part>
        ) : null}
        <p>{recorded(line)}</p>
        <Part title="Acknowledgement">
          {acknowledgement ? (
            <>
              <p>{`The customer acknowledged it on ${acknowledgement.on}, ${channelLabel(acknowledgement.channel)}.`}</p>
              {acknowledgement.note ? <Prose>{acknowledgement.note}</Prose> : null}
              <p className="text-xs text-muted-foreground">{recorded(acknowledgement)}</p>
            </>
          ) : (
            <Muted>No acknowledgement recorded.</Muted>
          )}
        </Part>
        {withdrawn ? (
          <p className="max-w-prose break-words whitespace-pre-line">
            {`Withdrawn ${formatInstant(withdrawn.at)} by ${withdrawn.by.name}: ${withdrawn.note}`}
          </p>
        ) : null}
      </CardContent>
    </Card>
  );
}

/** adviser-portal-disclosure "The page of one line" (DS23 to DS25). */
export function DisclosureLinePage() {
  const { id = "", disclosureId = "" } = useParams();
  const read = useGetDisclosureLineQuery({ customerId: id, disclosureId }, { refetchOnMountOrArgChange: true });
  const line = read.currentData;

  if (!line) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The disclosure line could not be read." : "Loading…"}</Muted>;
  }

  return (
    <Section title={`Disclosure of ${line.givenOn}`}>
      <div className="flex flex-col gap-1 text-sm">
        {line.withdrawn ? <p className="text-muted-foreground">Withdrawn</p> : null}
        <p>{`Given on ${line.givenOn}, ${channelLabel(line.channel)}.`}</p>
        <p>{inWritingWords(line)}</p>
      </div>
      <DisclosureLineActions key={line.id} customerId={id} line={line} />
      <Given line={line} />
      <OnTheFile line={line} />
      <Muted>
        {line.withdrawn
          ? "The customer no longer reads this line, and it counts for nothing."
          : "The customer reads this line in their portal, with these texts, without the notes and without who recorded it."}
      </Muted>
      <p className="text-sm">
        <Link to={disclosureRoute(id)} className={recordLinkClass}>
          Back to the disclosure
        </Link>
      </p>
    </Section>
  );
}
