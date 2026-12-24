import { useState } from "react";
import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { missingLabel, statedAmount } from "@/features/advice/adviceLabels";
import { AdviceRecordActions } from "@/features/advice/AdviceRecordActions";
import { AdviceRecordDocument } from "@/features/advice/AdviceRecordDocument";
import { channelLabel, gapLabel, outcomeLabel, projectionGapLabel, recordStatus } from "@/features/advice/adviceRecordLabels";
import {
  type AdviceDecision,
  type AdviceRecord,
  disclosureGap,
  isDocumentOnItsWay,
  lacksMoreThanDisclosure,
  lacksSomething,
  useGetAdviceRecordQuery,
} from "@/features/advice/adviceRecordsApi";
import { adviceRoute, assessmentRoute, factFindVersionRoute, Part, Prose, recordRoute, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { projectionName, ProjectionsBlock } from "@/features/advice/GoalProjections";
import { Labelled, RecommendationCard, recommendationName } from "@/features/advice/RecommendationCard";
import { DisclosureLink, RecordDisclosure } from "@/features/advice/RecordDisclosure";
import { recordName } from "@/features/advice/recordWrite";
import { RecordReview } from "@/features/adviceReview/AdviceReviewLines";
import { lowerFirst } from "@/features/dueDiligence/formFields";
import { isNotFound } from "@/features/dueDiligence/problems";
import { formatInstant } from "@/shared/time/instant";

/** AR4: what the platform still asks for, the one thing of this cut with a tone: it waits for a person of the firm. */
function StillNeeded({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const needsDisclosure = record.missing.includes(disclosureGap);
  const words = [
    ...record.missing.filter((gap) => gap !== disclosureGap).map(gapLabel),
    ...record.recommendations.flatMap((recommendation, index) =>
      recommendation.missing.map(
        (gap) => `Recommendation ${index + 1}, ${recommendationName(recommendation)}: ${gapLabel(gap)}`,
      ),
    ),
    ...record.projections.flatMap((projection, index) =>
      projection.missing.map(
        (gap) =>
          `Projection ${index + 1}, ${projection.goal.name ?? lowerFirst(projectionName(projection))}: ${projectionGapLabel(gap)}`,
      ),
    ),
  ];
  return (
    <Part title="Before this record can be given">
      {lacksSomething(record) ? (
        <ul
          data-tone="attention"
          className="list-disc rounded-lg bg-status-attention py-2 pr-3 pl-7 text-sm text-status-attention-foreground"
        >
          {words.map((word) => (
            <li key={word}>{word}</li>
          ))}
          {needsDisclosure ? (
            <li>
              <DisclosureLink customerId={customerId}>{gapLabel(disclosureGap)}</DisclosureLink>
            </li>
          ) : null}
        </ul>
      ) : (
        <p className="text-sm">Nothing is missing. You can give this record.</p>
      )}
      {needsDisclosure && !lacksMoreThanDisclosure(record) ? (
        <p className="max-w-prose text-sm">
          You can give this record if the customer was given all of the first stage on or before the day of the advice. The
          platform looks at that day, and not at today.
        </p>
      ) : null}
      <Muted>This is what the platform asks for. It does not say that the advice is good.</Muted>
    </Part>
  );
}

function RestsOn({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const { factFind, riskProfile, netWorth, given } = record;
  return (
    <Part title="What it rests on">
      {given ? null : <Muted>As it is now. It is fixed when the record is given.</Muted>}
      {factFind ? (
        <p className="text-sm">
          <Link to={factFindVersionRoute(customerId, factFind.version)} className={recordLinkClass}>
            {`Fact find: version ${factFind.version}`}
          </Link>
          {factFind.missing.length > 0 ? `. Not on it: ${factFind.missing.map(missingLabel).join(", ")}.` : null}
        </p>
      ) : (
        <p className="text-sm">No fact find.</p>
      )}
      {riskProfile ? (
        <p className="text-sm">
          <Link to={assessmentRoute(customerId, riskProfile.assessmentId)} className={recordLinkClass}>
            {`Risk profile: ${riskProfile.profile}, from the answers of ${riskProfile.statedOn}`}
          </Link>
          {riskProfile.withdrawn ? ". That assessment was withdrawn since." : null}
        </p>
      ) : (
        <p className="text-sm">No risk profile.</p>
      )}
      <RecordDisclosure customerId={customerId} record={record} />
      {given && netWorth ? (
        <p className="text-sm">
          {`Net worth on the platform then: ${statedAmount(netWorth.folded.total, netWorth.folded.currency)}`}
        </p>
      ) : null}
    </Part>
  );
}

function DecisionLines({ decision }: { decision: AdviceDecision }) {
  return (
    <div className="flex flex-col gap-2">
      <p className="text-sm">{`${outcomeLabel(decision.outcome)} on ${decision.decidedOn}. ${channelLabel(decision.channel)}.`}</p>
      <Labelled label="What was done to check that they understood">
        <Prose>{decision.understanding}</Prose>
      </Labelled>
      {decision.note ? (
        <Labelled label="Note">
          <Prose>{decision.note}</Prose>
        </Labelled>
      ) : null}
      <p className="text-xs text-muted-foreground">
        {`Recorded ${formatInstant(decision.recordedAt)} by ${decision.recordedBy.name}`}
      </p>
    </div>
  );
}

/** AR9: the line recorded last is the decision; the others stay under it. */
function CustomersDecision({ record }: { record: AdviceRecord }) {
  const { decision, decisions } = record;
  const earlier = decision ? decisions.filter((line) => line.recordedAt !== decision.recordedAt) : [];
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <Part title="The customer's decision">
          {decision ? <DecisionLines decision={decision} /> : <Muted>No decision recorded.</Muted>}
        </Part>
        {earlier.length > 0 ? (
          <Part title="Earlier entries">
            {earlier.map((line) => (
              <DecisionLines key={line.recordedAt} decision={line} />
            ))}
          </Part>
        ) : null}
      </CardContent>
    </Card>
  );
}

function Conduct({ conduct }: { conduct: AdviceRecord["conduct"] }) {
  const notes = [
    { label: "Conflicts of interest, and how the customer's interests came first", text: conduct?.conflicts },
    { label: "Extra care taken", text: conduct?.extraCare },
  ];
  return (
    <Card>
      <CardContent>
        <Part title="Your firm's notes">
          <Muted>The customer does not read these two.</Muted>
          {notes.map(({ label, text }) => (
            <Labelled key={label} label={label}>
              {text ? <Prose>{text}</Prose> : <Muted>Nothing written.</Muted>}
            </Labelled>
          ))}
        </Part>
      </CardContent>
    </Card>
  );
}

function Heading({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const { given, replaces, replacedBy, withdrawn } = record;
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm">{recordStatus({ status: record.status, replaced: replacedBy !== null })}</p>
      {given ? (
        <p className="text-sm">
          {`Given on ${given.on} by ${given.by.name}, ${channelLabel(given.channel)}. Fixed ${formatInstant(given.at)}. Adviser of the customer then: ${given.adviser.name}.`}
        </p>
      ) : null}
      {[
        { words: "Replaced by", other: replacedBy },
        { words: "Replaces", other: replaces },
      ].map(({ words, other }) =>
        other ? (
          <p key={words} className="text-sm">
            {`${words} `}
            <Link to={recordRoute(customerId, other.id)} className={recordLinkClass}>
              {recordName(other)}
            </Link>
            .
          </p>
        ) : null,
      )}
      {withdrawn ? (
        <p className="max-w-prose text-sm break-words whitespace-pre-line">
          {`Withdrawn ${formatInstant(withdrawn.at)} by ${withdrawn.by.name}: ${withdrawn.note}`}
        </p>
      ) : null}
    </div>
  );
}

/** How often the page reads the record again while its document is being made (AR27). */
const documentPollEvery = 5000;

/**
 * adviser-portal-advice-records "The page of a record" (AR3 to AR11): what the server worked out, the profile matches and
 * what is still missing, and what a person does with the record. The page works out neither.
 */
export function AdviceRecordPage() {
  const { id = "", recordId = "" } = useParams();
  const mayWrite = useMayWriteAdvice();
  const [waiting, setWaiting] = useState(false);
  const read = useGetAdviceRecordQuery(
    { customerId: id, recordId },
    { refetchOnMountOrArgChange: true, pollingInterval: waiting ? documentPollEvery : 0 },
  );
  const record = read.data;
  const stillWaiting = record !== undefined && record.id === recordId && isDocumentOnItsWay(record);
  if (stillWaiting !== waiting) {
    setWaiting(stillWaiting);
  }

  if (!record || record.id !== recordId) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The advice record could not be read." : "Loading…"}</Muted>;
  }

  const { scope, recommendations, given } = record;
  return (
    <Section title={record.title}>
      <Heading customerId={id} record={record} />
      {record.status === "InPreparation" ? <StillNeeded customerId={id} record={record} /> : null}
      {mayWrite ? <AdviceRecordActions customerId={id} record={record} /> : null}
      {record.status === "Given" && !record.replacedBy ? <RecordReview customerId={id} recordId={record.id} /> : null}
      <AdviceRecordDocument customerId={id} record={record} />
      <Card>
        <CardContent className="flex flex-col gap-4">
          <Part title="Nature and scope">
            {scope?.text ? <Prose>{scope.text}</Prose> : <Muted>Nothing written.</Muted>}
            {scope?.limits ? (
              <Labelled label="What it does not cover">
                <Prose>{scope.limits}</Prose>
              </Labelled>
            ) : null}
            {scope?.explainedOn ? <p className="text-sm">{`Explained to the customer on ${scope.explainedOn}`}</p> : null}
          </Part>
          <RestsOn customerId={id} record={record} />
        </CardContent>
      </Card>
      <Part title="Recommendations">
        {recommendations.length === 0 ? <Muted>No recommendation.</Muted> : null}
        {recommendations.map((recommendation) => (
          <RecommendationCard
            key={recommendation.id}
            recommendation={recommendation}
            profile={record.riskProfile?.profile ?? null}
            given={given !== null}
          />
        ))}
      </Part>
      <ProjectionsBlock record={record} />
      {record.otherAdvice || (record.replaces && record.changeFromEarlier) ? (
        <Card>
          <CardContent className="flex flex-col gap-4">
            {record.otherAdvice ? (
              <Part title="Other advice">
                <Prose>{record.otherAdvice}</Prose>
              </Part>
            ) : null}
            {record.replaces && record.changeFromEarlier ? (
              <Part title="Change from the earlier advice">
                <Prose>{record.changeFromEarlier}</Prose>
              </Part>
            ) : null}
          </CardContent>
        </Card>
      ) : null}
      <Conduct conduct={record.conduct} />
      {given ? <CustomersDecision record={record} /> : null}
      <p className="text-sm">
        <Link to={adviceRoute(id)} className={recordLinkClass}>
          Back to Advice
        </Link>
      </p>
    </Section>
  );
}
