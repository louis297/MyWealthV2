import { type FormEvent, useId, useState } from "react";
import { Messages, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { type AdviceReviewRead, type AdviceReviewReason, useDecideNoNewAdviceMutation } from "@/features/adviceReview/adviceReviewApi";
import { adviceReasonWords } from "@/features/adviceReview/adviceReviewLabels";
import { ChoiceBox, TextAreaField, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages, isConflict, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";

/** advice-review R29: a decision names at most 50 reasons, with a note of at most 2,000 characters. */
const maxReasons = 50;
const noteMaxLength = 2000;

/** A reason as the form lists it: a note that a person wrote is given with its writer. */
function listedWords(reason: AdviceReviewReason) {
  return `${adviceReasonWords(reason)}${reason.raisedBy ? ` Raised by ${reason.raisedBy.name}` : ""}`;
}

/**
 * adviser-portal-advice-records "The review of advice" (AR37): the decision of a person who looked and gave no new advice.
 * It states what the platform keeps, and where advice begins (advice-review R32). The note is held here and nowhere else.
 */
export function NoNewAdviceForm({ customerId, review }: { customerId: string; review: AdviceReviewRead }) {
  const id = useId();
  const [decide, deciding] = useDecideNoNewAdviceMutation();
  // The reasons a person took the tick from; every other open reason is ticked, also one that a later read brings.
  const [left, setLeft] = useState<string[]>([]);
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const ticked = review.reasons
    .map((reason) => reason.id)
    .filter((reasonId) => !left.includes(reasonId))
    .slice(0, maxReasons);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const written = note.trim();
    if (written === "") {
      setProblems({ fields: { Note: ["Enter a note."] }, general: [] });
      return;
    }
    setProblems(noProblems);
    try {
      await decide({ customerId, reasons: ticked, note: written }).unwrap();
      setNote("");
      setLeft([]);
    } catch (error: unknown) {
      setProblems(
        isConflict(error)
          ? { fields: {}, general: ["The fact find was changed a moment ago. Read it and try again."] }
          : problemsOf(error, ["Reasons", "Note"]),
      );
    }
  }

  return (
    <Section title="No new advice">
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <Messages messages={problems.general} />
            {review.reasons.length === 0 ? (
              <p className="text-sm">
                No reason is open. You can still record that you looked at this customer&apos;s advice; the next review then
                counts from today.
              </p>
            ) : (
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-1 text-sm font-medium">The reasons this closes</legend>
                {review.reasons.map((reason) => {
                  const checked = ticked.includes(reason.id);
                  return (
                    <ChoiceBox
                      key={reason.id}
                      id={`${id}-${reason.id}`}
                      label={listedWords(reason)}
                      checked={checked}
                      disabled={!checked && ticked.length >= maxReasons}
                      onChange={(on) => setLeft(toggle(left, reason.id, !on))}
                    />
                  );
                })}
              </fieldset>
            )}
            <FieldMessages messages={problems.fields.Reasons} />
            <TextAreaField
              id={`${id}-note`}
              label="Note"
              hint="What you looked at, and why no new advice follows."
              maxLength={noteMaxLength}
              value={note}
              messages={problems.fields.Note}
              onChange={setNote}
            />
            <p className="max-w-prose text-sm">
              You are stating that you looked at this customer&apos;s advice again and gave them no new advice. The platform
              keeps the fact find and the risk profile as they are now. If you told the customer to keep, change or leave a
              portfolio, that is advice: write an advice record instead.
            </p>
            <div>
              <Button type="submit" disabled={deciding.isLoading}>
                Record no new advice
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
