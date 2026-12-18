import { useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, FormActions, Messages, recordLinkClass, Section, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useRecordActionMutation, type DueDiligenceRecord } from "@/features/dueDiligence/dueDiligenceApi";
import { levelLabel, partyName, riskRatingLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
import { useGetReviewQuery } from "@/features/review/reviewApi";
import { reasonKindLabel } from "@/features/review/reviewLabels";
import { relianceDecisionLine } from "@/features/dueDiligence/RelianceLines";
import { holdsCompliancePermissions } from "@/features/session/roles";

const fieldNames = ["RiskRating", "RiskRatingReason", "Note", "Level"];

/**
 * adviser-portal-due-diligence "The decision card" (point 6): on the tab, so that the person decides with the record
 * and the evidence in front of them. A TenantAdmin other than the person who submitted approves with the level and a
 * risk rating of the firm's list and a reason, or declines with a note. The server decides who may (R17).
 */
export function DecisionCard({
  customerId,
  record,
  refetch,
}: {
  customerId: string;
  record: DueDiligenceRecord;
  refetch: () => unknown;
}) {
  const me = useAppSelector((state) => state.session.currentUser);
  const riskRatings = useAppSelector((state) => state.session.tenant?.riskRatings ?? []);
  const [send, sending] = useRecordActionMutation();
  const [riskRating, setRiskRating] = useState("");
  const [reason, setReason] = useState("");
  const [note, setNote] = useState("");
  const [declining, setDeclining] = useState(false);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);

  const submission = record.submission;
  // adviser-portal-due-diligence-enhanced "The decision card": the level is the level the record was prepared at
  // (due-diligence-enhanced R5), and a rating whose requiresEnhanced is true is not approved at the standard level (R28).
  const level = record.level;
  const chosen = riskRatings.find((rating) => rating.name === riskRating);
  const needsEnhanced = level === "Standard" && chosen?.requiresEnhanced === true;
  const held = screeningHolds(record);
  if (submission?.status !== "Submitted") {
    return null;
  }
  // KY15 R24, the spec of the role ComplianceOfficer: the card is for a holder of the set of permissions the server names, whatever the role.
  if (!me || !holdsCompliancePermissions(me)) {
    return <p className="text-sm text-muted-foreground">This record waits for a decision.</p>;
  }

  if (submission.submittedBy?.id === me.id) {
    return (
      <Section title="Decision">
        <Card>
          <CardContent>
            <p className="text-sm">You submitted this record. Another person decides.</p>
          </CardContent>
        </Card>
      </Section>
    );
  }

  async function decide(action: "approve" | "decline", body: Record<string, unknown>) {
    setProblems(noProblems);
    setConflict(false);
    try {
      await send({ customerId, action, body: { ...body, rowVersion: record.rowVersion } }).unwrap();
      setDeclining(false);
    } catch (error: unknown) {
      setDeclining(false);
      if (isConflict(error)) {
        setConflict(true);
        void refetch();
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Decision">
      <Card>
        <CardContent className="flex flex-col gap-4">
          {conflict ? <ConflictNotice /> : null}
          <Messages messages={problems.general} />
          <ScreeningSentences customerId={customerId} sentences={held.sentences} />
          {/* adviser-portal-due-diligence-identity-checks IC14: an open link is said and disables nothing (R30). */}
          {record.parties
            .filter((party) => party.linkOpen)
            .map((party) => (
              <p key={party.id} className="text-sm text-status-attention-foreground">
                {`${partyName(party)}: a link of an electronic verification is open. The person is not yet bound to the identity that was verified. An approval is not held by it.`}
              </p>
            ))}
          {/* adviser-portal-due-diligence-reliance RL11: a party that rests on another firm is said, in no tone of attention. */}
          {record.parties
            .filter((party) => party.reliedOn)
            .map((party) => (
              <p key={`${party.id}-reliance`} className="text-sm">
                {relianceDecisionLine(partyName(party), party)}
              </p>
            ))}
          {record.approved ? <ReviewSentences customerId={customerId} number={submission.number} /> : null}
          <p className="text-sm">Level: {levelLabel(level)}</p>
          {level === "Enhanced" ? (
            <p className="text-xs text-muted-foreground">
              The record was prepared at this level. To decide at another level, return it to preparation.
            </p>
          ) : null}
          <FieldMessages messages={fields.Level} />
          <SelectField id="dd-risk-rating" width="long" label="Risk rating" value={riskRating} onChange={(event) => setRiskRating(event.target.value)}>
            {riskRatings.map((rating) => (
              <SelectItem key={rating.name} value={rating.name}>
                {rating.requiresEnhanced ? `${riskRatingLabel(rating)} — needs enhanced due diligence` : riskRatingLabel(rating)}
              </SelectItem>
            ))}
          </SelectField>
          {needsEnhanced ? (
            <p className="text-sm text-status-attention-foreground">
              This rating needs enhanced due diligence. Return the record so that it is prepared at that level, or choose
              another rating.
            </p>
          ) : null}
          <FieldMessages messages={fields.RiskRating} />
          <Field width="full">
            <FieldLabel htmlFor="dd-risk-rating-reason">Reason for the rating</FieldLabel>
            <Textarea id="dd-risk-rating-reason" value={reason} maxLength={1000} onChange={(event) => setReason(event.target.value)} />
            <FieldMessages messages={fields.RiskRatingReason} />
          </Field>
          <Field width="full">
            <FieldLabel htmlFor="dd-decision-note">Note</FieldLabel>
            <Textarea id="dd-decision-note" value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
            <FieldMessages messages={fields.Note} />
          </Field>
          <FormActions>
            <Button
              type="button"
              disabled={sending.isLoading || needsEnhanced || held.disables}
              onClick={() =>
                void decide("approve", {
                  level,
                  riskRating: riskRating || null,
                  riskRatingReason: reason.trim() || null,
                  note: note.trim() || null,
                })
              }
            >
              Approve
            </Button>
            <Button type="button" variant="destructive" disabled={sending.isLoading} onClick={() => setDeclining(true)}>
              Decline
            </Button>
          </FormActions>
          <TextDialog
            open={declining}
            title="Decline the record"
            label="Note"
            confirmLabel="Decline"
            busy={sending.isLoading}
            onConfirm={(text) => void decide("decline", { note: text })}
            onClose={() => setDeclining(false)}
          />
        </CardContent>
      </Card>
    </Section>
  );
}

/**
 * A sentence of the card; with `link`, its last words "the Screening page." are a link to that page. A sentence of
 * what holds the approval is in the tone `attention`; the others inform.
 */
type ScreeningSentence = { text: string; link: boolean; holds?: boolean };

/**
 * adviser-portal-due-diligence-screening "The decision card": what of the screening holds the approval, said before
 * the form is sent, from `screening` of the record read, its level and its enhanced part. The first of the three cases
 * that applies is shown, and the two of a match beside it. The server still decides (R33 to R35).
 */
function screeningHolds(record: DueDiligenceRecord): { sentences: ScreeningSentence[]; disables: boolean } {
  const { screened, hitsToDecide = 0, matches = [], approvalWaits } = record.screening;
  const sentences: ScreeningSentence[] = [];
  let disables = false;
  if (hitsToDecide > 0) {
    sentences.push({
      text:
        hitsToDecide === 1
          ? "1 hit is not decided. Decide it on the Screening page."
          : `${hitsToDecide} hits are not decided. Decide them on the Screening page.`,
      link: true,
      holds: true,
    });
    disables = true;
  } else if (screened === false && approvalWaits) {
    sentences.push({
      text: "No screening answer covers every party yet. Wait for the answer, or record your own search on the Screening page.",
      link: true,
      holds: true,
    });
    disables = true;
  } else if (screened === false) {
    sentences.push({
      text: "No screening answer covers every party yet. Your firm's setting lets you approve before it; the decision keeps that no answer was there.",
      link: false,
    });
  }
  const pepCircumstance = record.level === "Enhanced" && (record.enhanced?.circumstances ?? []).includes("PoliticallyExposedPerson");
  if (matches.includes("PoliticallyExposedPerson") && !pepCircumstance) {
    sentences.push({
      text: "A hit as a politically exposed person is marked as a match. The record is approved only at the enhanced level with that circumstance. Return it so that it is prepared so.",
      link: false,
      holds: true,
    });
    disables = true;
  }
  if (matches.includes("Sanctions")) {
    sentences.push({
      text: "A hit on a sanctions list is marked as a match, and the customer is restricted. An approval lifts no restriction.",
      link: false,
    });
  }
  return { sentences, disables };
}

const linkWords = "the Screening page.";

function ScreeningSentences({ customerId, sentences }: { customerId: string; sentences: ScreeningSentence[] }) {
  if (sentences.length === 0) {
    return null;
  }
  return (
    <div className="flex flex-col gap-1 text-sm">
      {sentences.map((sentence) =>
        sentence.link && sentence.text.endsWith(linkWords) ? (
          <p key={sentence.text} className={sentence.holds ? "text-status-attention-foreground" : undefined}>
            {sentence.text.slice(0, -linkWords.length)}the{" "}
            <Link to={dueDiligenceRoute(customerId, "/screening")} className={recordLinkClass}>
              Screening page
            </Link>
            .
          </p>
        ) : (
          <p key={sentence.text} className={sentence.holds ? "text-status-attention-foreground" : undefined}>
            {sentence.text}
          </p>
        ),
      )}
    </div>
  );
}

/**
 * adviser-portal-due-diligence-review "The decision card": for a record with an approval and a change that waits, which
 * open reasons the approval closes, those the submission answers (R23, R24), and how many were raised after it was
 * submitted. The review is read only here, so only while such a card is shown. The numbers are of the reasons the
 * caller reads.
 */
function ReviewSentences({ customerId, number }: { customerId: string; number: number }) {
  const review = useGetReviewQuery(customerId, { refetchOnMountOrArgChange: true });
  const reasons = review.data?.reasons ?? [];
  const answered = reasons.filter((reason) => reason.answeredBy === number);
  const later = reasons.filter((reason) => reason.answeredBy === null);
  const names = [...new Set(answered.map((reason) => reasonKindLabel(reason.kind)))];
  if (answered.length === 0 && later.length === 0) {
    return null;
  }
  return (
    <div className="flex flex-col gap-1 text-sm">
      {answered.length > 0 ? (
        <p>
          {answered.length === 1
            ? `Approving this submission closes 1 review reason: ${names.join(", ")}.`
            : `Approving this submission closes ${answered.length} review reasons: ${names.join(", ")}.`}
        </p>
      ) : null}
      {later.length > 0 ? (
        <p>
          {later.length === 1
            ? "1 was raised after it was submitted. The approval does not close it."
            : `${later.length} were raised after it was submitted. The approval does not close them.`}
        </p>
      ) : null}
    </div>
  );
}
