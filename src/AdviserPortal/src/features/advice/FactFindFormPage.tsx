import { type FormEvent, type ReactNode, useState } from "react";
import { useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FieldRow, FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { type FactFind, useGetFactFindQuery, useSaveFactFindMutation } from "@/features/advice/adviceApi";
import { CurrencySelect } from "@/features/advice/CurrencySelect";
import { importances, lineKinds } from "@/features/advice/adviceLabels";
import { adviceRoute, today, WritersOnly } from "@/features/advice/adviceParts";
import {
  bodyOf,
  draftOf,
  draftOver,
  emptyDraft,
  type FactFindDraft,
  type GoalDraft,
  holdsSomething,
  type LineDraft,
  maxGoals,
  maxLines,
  newGoal,
  newLine,
  type PartName,
} from "@/features/advice/factFindWrite";
import { SavedByAnother } from "@/features/advice/SavedByAnother";
import { ChoiceBox, TextAreaField } from "@/features/dueDiligence/formFields";
import { FieldMessages, isConflict, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";

/** The parts of a fact find as the API names them in `errors` (fact-finds §8.2). */
const fieldNames = ["Situation", "Lines", "SavingsPerYear", "Note", "Needs", "Experience", "Goals"];

const textMaxLength = 2000;
const nameMaxLength = 100;

/** One part of the form: the checkbox Asked and, when it is ticked, the day and the fields of the part. */
function FormPart({
  title,
  name,
  asked,
  statedOn,
  messages,
  onAsked,
  onStatedOn,
  children,
}: {
  title: string;
  name: PartName;
  asked: boolean;
  statedOn: string;
  messages?: string[];
  onAsked: (asked: boolean) => void;
  onStatedOn: (day: string) => void;
  children: ReactNode;
}) {
  return (
    <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
      <legend className="px-1 text-sm font-medium">{title}</legend>
      <ChoiceBox id={`fact-find-${name}-asked`} label="Asked" checked={asked} onChange={onAsked} />
      {asked ? (
        <>
          <TextField
            id={`fact-find-${name}-stated-on`}
            width="short"
            type="date"
            label="The customer said this on"
            value={statedOn}
            onChange={(event) => onStatedOn(event.target.value)}
          />
          <FieldMessages messages={messages} />
          {children}
        </>
      ) : (
        <FieldMessages messages={messages} />
      )}
    </fieldset>
  );
}

/** A row of a list, with a line under it: on a narrow window its fields are one under the other. */
function ListRow({ children }: { children: ReactNode }) {
  return <div className="flex flex-col gap-3 border-b pb-3">{children}</div>;
}

function LineRow({ line, onChange, onRemove }: { line: LineDraft; onChange: (change: Partial<LineDraft>) => void; onRemove: () => void }) {
  const id = `fact-find-line-${line.key}`;
  return (
    <ListRow>
      <FieldRow>
        <SelectField id={`${id}-kind`} label="Kind" value={line.kind} onChange={(event) => onChange({ kind: event.target.value })}>
          {lineKinds.map((kind) => (
            <SelectItem key={kind.value} value={kind.value}>
              {kind.label}
            </SelectItem>
          ))}
        </SelectField>
        <TextField id={`${id}-name`} label="What" maxLength={nameMaxLength} value={line.name} onChange={(event) => onChange({ name: event.target.value })} />
        <TextField id={`${id}-amount`} width="short" label="Amount" inputMode="decimal" value={line.amount} onChange={(event) => onChange({ amount: event.target.value })} />
        <CurrencySelect id={`${id}-currency`} label="Currency" value={line.currency} onChange={(currency) => onChange({ currency })} />
        <Button type="button" variant="outline" onClick={onRemove} aria-label={line.name ? `Remove ${line.name}` : "Remove this line"}>
          Remove
        </Button>
      </FieldRow>
    </ListRow>
  );
}

function GoalRow({ goal, onChange, onRemove }: { goal: GoalDraft; onChange: (change: Partial<GoalDraft>) => void; onRemove: () => void }) {
  const id = `fact-find-goal-${goal.key}`;
  return (
    <ListRow>
      <FieldRow>
        <TextField id={`${id}-name`} width="long" label="Goal" maxLength={nameMaxLength} value={goal.name} onChange={(event) => onChange({ name: event.target.value })} />
        <SelectField id={`${id}-importance`} width="short" label="Importance" value={goal.importance} onChange={(event) => onChange({ importance: event.target.value })}>
          {importances.map((importance) => (
            <SelectItem key={importance.value} value={importance.value}>
              {importance.label}
            </SelectItem>
          ))}
        </SelectField>
        <Button type="button" variant="outline" onClick={onRemove} aria-label={goal.name ? `Remove ${goal.name}` : "Remove this goal"}>
          Remove
        </Button>
      </FieldRow>
      <FieldRow>
        <TextField
          id={`${id}-amount`}
          width="short"
          label="Amount in today's money"
          inputMode="decimal"
          value={goal.amount}
          onChange={(event) => onChange({ amount: event.target.value })}
        />
        <CurrencySelect id={`${id}-currency`} label="Currency" value={goal.currency} onChange={(currency) => onChange({ currency })} />
        <TextField id={`${id}-by`} width="short" type="date" label="By" value={goal.targetDate} onChange={(event) => onChange({ targetDate: event.target.value })} />
      </FieldRow>
    </ListRow>
  );
}

function FactFindForm({ customerId }: { customerId: string }) {
  const navigate = useNavigate();
  const currency = useAppSelector((state) => state.session.tenant?.reportingCurrency ?? "");
  const read = useGetFactFindQuery(customerId, { skip: !customerId, refetchOnMountOrArgChange: true });
  const [save, saving] = useSaveFactFindMutation();
  // The version the person writes on. A later read takes its place only when they say so, so a save never carries the row
  // version of something they were not told about.
  const [factFind, setFactFind] = useState<FactFind | null>(null);
  const [draft, setDraft] = useState<FactFindDraft | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);

  // From the read this form sent, never from the one the tab left behind: the row version of the save is its own.
  if (read.data && !read.isFetching && draft === null) {
    setFactFind(read.data);
    setDraft(draftOf(read.data, currency));
  }

  if (read.isError && !read.data) {
    return <Muted>The fact find could not be read.</Muted>;
  }
  if (!read.data || draft === null) {
    return <Muted>Loading…</Muted>;
  }

  function change<P extends PartName>(part: P, patch: Partial<FactFindDraft[P]>) {
    setDraft((previous) => (previous ? { ...previous, [part]: { ...previous[part], ...patch } } : previous));
  }

  /** AV6: a part ticked for the first time gets today's date. Unticking one that holds something asks first. */
  function onAsked(part: PartName, asked: boolean) {
    if (!draft) {
      return;
    }
    if (asked) {
      change(part, { asked: true, statedOn: today() });
    } else if (!holdsSomething(draft, part) || window.confirm("This removes what is written in this part.")) {
      change(part, emptyDraft(currency)[part]);
    }
  }

  function changeLine(key: number, patch: Partial<LineDraft>) {
    change("situation", { lines: situation.lines.map((line) => (line.key === key ? { ...line, ...patch } : line)) });
  }

  function changeGoal(key: number, patch: Partial<GoalDraft>) {
    change("goals", { items: goals.items.map((goal) => (goal.key === key ? { ...goal, ...patch } : goal)) });
  }

  /** AV7: after a 409, the version to write on is the other one, with what was typed or with what it holds. */
  function choose(next: (saved: FactFind) => FactFindDraft) {
    if (read.data) {
      setFactFind(read.data);
      setDraft(next(read.data));
      setProblems(noProblems);
      setConflict(false);
    }
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!factFind || !draft || conflict) {
      return;
    }
    setProblems(noProblems);
    try {
      await save({ customerId, body: bodyOf(factFind, draft) }).unwrap();
      void navigate(adviceRoute(customerId));
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const { situation, needs, experience, goals } = draft;
  const errors = problems.fields;
  return (
    <Section title="Edit the fact find">
      {conflict ? (
        <SavedByAnother
          read={read}
          onLoad={() => choose((saved) => draftOf(saved, currency))}
          onKeep={() => choose((saved) => draftOver(draft, saved))}
        />
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <FormPart
              title="Financial situation"
              name="situation"
              asked={situation.asked}
              statedOn={situation.statedOn}
              messages={errors.Situation}
              onAsked={(asked) => onAsked("situation", asked)}
              onStatedOn={(statedOn) => change("situation", { statedOn })}
            >
              {situation.lines.map((line) => (
                <LineRow
                  key={line.key}
                  line={line}
                  onChange={(patch) => changeLine(line.key, patch)}
                  onRemove={() => change("situation", { lines: situation.lines.filter((item) => item.key !== line.key) })}
                />
              ))}
              <FieldMessages messages={errors.Lines} />
              {situation.lines.length < maxLines ? (
                <div>
                  <Button type="button" variant="outline" size="sm" onClick={() => change("situation", { lines: [...situation.lines, newLine(currency)] })}>
                    Add a line
                  </Button>
                </div>
              ) : null}
              <Muted>
                Lines are for what is not an account here: a salary, a home, a mortgage. Accounts with your firm and accounts
                recorded here are counted from the platform.
              </Muted>
              <FieldRow>
                <TextField
                  id="fact-find-savings"
                  width="short"
                  label="Can put aside in a year"
                  inputMode="decimal"
                  value={situation.savings}
                  onChange={(event) => change("situation", { savings: event.target.value })}
                />
                <CurrencySelect
                  id="fact-find-savings-currency"
                  label="Currency of what they put aside"
                  value={situation.savingsCurrency}
                  onChange={(savingsCurrency) => change("situation", { savingsCurrency })}
                />
              </FieldRow>
              <FieldMessages messages={errors.SavingsPerYear} />
              <TextAreaField
                id="fact-find-note"
                label="Anything else about their situation"
                maxLength={textMaxLength}
                value={situation.note}
                messages={errors.Note}
                onChange={(note) => change("situation", { note })}
              />
            </FormPart>
            <FormPart
              title="Needs"
              name="needs"
              asked={needs.asked}
              statedOn={needs.statedOn}
              messages={errors.Needs}
              onAsked={(asked) => onAsked("needs", asked)}
              onStatedOn={(statedOn) => change("needs", { statedOn })}
            >
              <TextAreaField
                id="fact-find-needs"
                label="What the customer needs"
                maxLength={textMaxLength}
                value={needs.text}
                onChange={(text) => change("needs", { text })}
              />
            </FormPart>
            <FormPart
              title="Investment experience"
              name="experience"
              asked={experience.asked}
              statedOn={experience.statedOn}
              messages={errors.Experience}
              onAsked={(asked) => onAsked("experience", asked)}
              onStatedOn={(statedOn) => change("experience", { statedOn })}
            >
              <TextAreaField
                id="fact-find-experience"
                label="What the customer has invested in before"
                hint="If they have never invested, say so."
                maxLength={textMaxLength}
                value={experience.text}
                onChange={(text) => change("experience", { text })}
              />
            </FormPart>
            <FormPart
              title="Goals"
              name="goals"
              asked={goals.asked}
              statedOn={goals.statedOn}
              messages={errors.Goals}
              onAsked={(asked) => onAsked("goals", asked)}
              onStatedOn={(statedOn) => change("goals", { statedOn })}
            >
              {goals.items.map((goal) => (
                <GoalRow
                  key={goal.key}
                  goal={goal}
                  onChange={(patch) => changeGoal(goal.key, patch)}
                  onRemove={() => change("goals", { items: goals.items.filter((item) => item.key !== goal.key) })}
                />
              ))}
              {goals.items.length < maxGoals ? (
                <div>
                  <Button type="button" variant="outline" size="sm" onClick={() => change("goals", { items: [...goals.items, newGoal(currency)] })}>
                    Add a goal
                  </Button>
                </div>
              ) : null}
            </FormPart>
            <FormActions>
              <Button type="submit" disabled={conflict || saving.isLoading}>
                Save
              </Button>
              <Button type="button" variant="outline" onClick={() => void navigate(adviceRoute(customerId))}>
                Cancel
              </Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

/** adviser-portal-advice "The form of the fact find" (AV6, AV7): the whole document, one form for the four parts. */
export function FactFindFormPage() {
  const { id = "" } = useParams();
  return (
    <WritersOnly>
      <FactFindForm customerId={id} />
    </WritersOnly>
  );
}
