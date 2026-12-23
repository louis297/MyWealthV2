import { useState } from "react";
import { Messages, SelectField, TextField, FieldRow } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import type { Account } from "@/features/accounts/accountsApi";
import type { FactFindGoal } from "@/features/advice/adviceApi";
import { statedAmount } from "@/features/advice/adviceLabels";
import { goneGoal } from "@/features/advice/adviceRecordLabels";
import {
  type GoalProjection,
  type ProjectionAssumptions,
  usePreviewGoalProjectionMutation,
} from "@/features/advice/adviceRecordsApi";
import { CurrencySelect } from "@/features/advice/CurrencySelect";
import { WorkedOut } from "@/features/advice/GoalProjections";
import { hasOnlyNumbers, inputsOf, isNumber, type ProjectionDraft } from "@/features/advice/projectionWrite";
import type { Amount } from "@/features/dueDiligence/dueDiligenceApi";
import { ChoiceBox, Hint, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";

/** The fields of the preview as the API names them in `errors` (goal-projections §8.2). */
const fieldNames = ["GoalId", "Currency", "AccountIds", "OtherAmount", "ContributionPerYear", "ReturnProfile", "SpendingYears"];

/** What the form offers for a projection. */
export type ProjectionChoices = {
  goals: FactFindGoal[];
  /** The Open accounts of the Customer, of either custody mode. */
  accounts: Pick<Account, "id" | "name" | "currency">[];
  returns: ProjectionAssumptions["returns"];
  profile: string | null;
  savingsPerYear: Amount | null;
};

function NumberField({
  id,
  label,
  hint,
  value,
  messages,
  onChange,
}: {
  id: string;
  label: string;
  hint?: string;
  value: string;
  messages?: string[];
  onChange: (value: string) => void;
}) {
  return (
    <div className="flex flex-col gap-1">
      <TextField id={id} width="short" label={label} inputMode="decimal" value={value} onChange={(event) => onChange(event.target.value)} />
      {hint ? <Hint>{hint}</Hint> : null}
      <FieldMessages messages={isNumber(value) ? messages : ["Enter a number."]} />
    </div>
  );
}

/**
 * adviser-portal-advice-records "A projection in the form" (AR29, AR30). The person chooses everything a projection counts and
 * assumes; the form copies nothing from the fact find or the risk profile, and the server works the figures out.
 */
export function ProjectionFields({
  customerId,
  number,
  item,
  stored,
  others,
  choices,
  onChange,
  onRemove,
}: {
  customerId: string;
  number: number;
  item: ProjectionDraft;
  /** The accounts of the record as it was read, for the name of one that is no longer offered. */
  stored: GoalProjection["accounts"];
  /** The other projections of the form: a goal and an account are in one of them only. */
  others: ProjectionDraft[];
  choices: ProjectionChoices;
  onChange: (change: Partial<ProjectionDraft>) => void;
  onRemove: () => void;
}) {
  const id = `projection-${item.key}`;
  const [preview, previewing] = usePreviewGoalProjectionMutation();
  const [answer, setAnswer] = useState<{ inputs: string; projection: GoalProjection } | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const inputs = inputsOf(item);
  // The answer is of the fields it was asked for: once one of them changes, it is of nothing on the page.
  const workedOut = answer?.inputs === JSON.stringify(inputs) ? answer.projection : null;

  async function onWorkOut() {
    setProblems(noProblems);
    try {
      const projection = await preview({ customerId, body: inputs }).unwrap();
      setAnswer({ inputs: JSON.stringify(inputs), projection });
    } catch (error: unknown) {
      setAnswer(null);
      setProblems(problemsOf(error, fieldNames));
    }
  }

  const goals = choices.goals.filter((goal) => goal.id === item.goalId || !others.some((other) => other.goalId === goal.id));
  const goalIsGone = item.goalId !== "" && !goals.some((goal) => goal.id === item.goalId);
  const accounts = choices.accounts
    .filter((account) => account.currency === item.currency && !others.some((other) => other.accountIds.includes(account.id)))
    .map(({ id: accountId, name }) => ({ id: accountId, label: name }));
  const closed = stored
    .filter((account) => item.accountIds.includes(account.id) && !choices.accounts.some((open) => open.id === account.id))
    .map(({ id: accountId, name }) => ({ id: accountId, label: `${name} (no longer open)` }));
  const hasReturn = choices.returns.some((entry) => entry.profile === item.returnProfile);
  const savings = choices.savingsPerYear?.currency === item.currency ? choices.savingsPerYear : null;
  const errors = problems.fields;

  return (
    <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
      <legend className="px-1 text-sm font-medium">{`Projection ${number}`}</legend>
      <FieldRow>
        <SelectField id={`${id}-goal`} width="long" label="Goal" value={item.goalId} onChange={(event) => onChange({ goalId: event.target.value })}>
          {goals.map((goal) => (
            <SelectItem key={goal.id} value={goal.id}>
              {`${goal.name}, ${goal.targetDate ? `by ${goal.targetDate}` : "no target date"}`}
            </SelectItem>
          ))}
          {goalIsGone ? <SelectItem value={item.goalId}>{goneGoal}</SelectItem> : null}
        </SelectField>
        <CurrencySelect
          id={`${id}-currency`}
          label="Currency"
          value={item.currency}
          // The accounts that were ticked are in the other currency.
          onChange={(currency) => onChange({ currency, accountIds: [] })}
        />
        <Button type="button" variant="outline" onClick={onRemove} aria-label={`Remove projection ${number}`}>
          Remove
        </Button>
      </FieldRow>
      <FieldMessages messages={[...(errors.GoalId ?? []), ...(errors.Currency ?? [])]} />
      {accounts.length + closed.length > 0 ? (
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-sm font-medium">Accounts that count</legend>
          {[...accounts, ...closed].map((account) => (
            <ChoiceBox
              key={account.id}
              id={`${id}-account-${account.id}`}
              label={account.label}
              checked={item.accountIds.includes(account.id)}
              onChange={(on) => onChange({ accountIds: toggle(item.accountIds, account.id, on) })}
            />
          ))}
        </fieldset>
      ) : null}
      <FieldMessages messages={errors.AccountIds} />
      <NumberField
        id={`${id}-other`}
        label="Other money that counts"
        hint="Money that is in none of these accounts, such as savings the customer will pay in."
        value={item.otherAmount}
        messages={errors.OtherAmount}
        onChange={(otherAmount) => onChange({ otherAmount })}
      />
      <NumberField
        id={`${id}-added`}
        label="Added each year"
        hint={savings ? `The customer said they can put aside ${statedAmount(savings.amount, savings.currency)} a year.` : undefined}
        value={item.contributionPerYear}
        messages={errors.ContributionPerYear}
        onChange={(contributionPerYear) => onChange({ contributionPerYear })}
      />
      <div className="flex flex-col gap-2">
        <p className="text-sm">
          {choices.profile ? `The customer's risk profile: ${choices.profile}.` : "The customer has no risk profile."}
        </p>
        <SelectField
          id={`${id}-return`}
          width="long"
          label="Assume the return of"
          value={item.returnProfile}
          onChange={(event) => onChange({ returnProfile: event.target.value })}
        >
          {choices.returns.map((entry) => (
            <SelectItem key={entry.profile} value={entry.profile}>
              {`${entry.profile}: ${entry.percent} % a year`}
            </SelectItem>
          ))}
          {item.returnProfile && !hasReturn ? (
            <SelectItem value={item.returnProfile}>{`${item.returnProfile}: no return assumed`}</SelectItem>
          ) : null}
        </SelectField>
        <FieldMessages messages={errors.ReturnProfile} />
      </div>
      <NumberField
        id={`${id}-spending`}
        label="Spent over this many years"
        value={item.spendingYears}
        messages={errors.SpendingYears}
        onChange={(spendingYears) => onChange({ spendingYears })}
      />
      <Messages messages={problems.general} />
      <div>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={!hasOnlyNumbers(item) || previewing.isLoading}
          onClick={() => void onWorkOut()}
        >
          Work it out
        </Button>
      </div>
      {workedOut ? <WorkedOut projection={workedOut} /> : null}
    </fieldset>
  );
}
