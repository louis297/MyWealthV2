import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, FormActions, Messages, Section, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useRecordActionMutation, type DueDiligenceRecord } from "@/features/dueDiligence/dueDiligenceApi";
import { levelLabel, riskRatingLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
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
              disabled={sending.isLoading || needsEnhanced}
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
