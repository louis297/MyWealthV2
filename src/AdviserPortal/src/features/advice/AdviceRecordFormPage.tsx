import { type FormEvent, useState } from "react";
import { useNavigate, useParams, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FieldRow, FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { type Account, useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { type FactFindGoal, useGetFactFindQuery, useGetRiskProfileQuery } from "@/features/advice/adviceApi";
import { adviceRoute, recordRoute, WritersOnly } from "@/features/advice/adviceParts";
import { actions, newAccount } from "@/features/advice/adviceRecordLabels";
import {
  type AdviceRecord,
  type AdviceRecordLine,
  useCreateAdviceRecordMutation,
  useGetAdviceRecordQuery,
  useGetCustomerAdviceRecordsQuery,
  useGetProjectionAssumptionsQuery,
  useSaveAdviceRecordMutation,
} from "@/features/advice/adviceRecordsApi";
import { type ProjectionChoices, ProjectionFields } from "@/features/advice/ProjectionFields";
import { hasOnlyNumbers, maxProjections, newProjection, type ProjectionDraft } from "@/features/advice/projectionWrite";
import {
  changesPortfolio,
  documentOf,
  draftOfRecord,
  draftOver,
  emptyRecord,
  maxRecommendations,
  namesPortfolio,
  newAccountValue,
  newRecommendation,
  type RecommendationDraft,
  recordName,
  type RecordDraft,
} from "@/features/advice/recordWrite";
import { SavedByAnother } from "@/features/advice/SavedByAnother";
import { GiveCloses } from "@/features/adviceReview/AdviceReviewLines";
import { ChoiceBox, Hint, TextAreaField, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages, isConflict, isNotFound, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { type Portfolio, useGetPortfoliosQuery } from "@/features/portfolios/portfoliosApi";

/** The keys of `errors` the form has a place for (advice-records §8.2). */
const fieldNames = ["Title", "Scope", "Replaces", "ChangeFromEarlier", "Recommendations", "Projections", "OtherAdvice", "Conduct"];

const titleMaxLength = 100;
const textMaxLength = 2000;
const otherAdviceMaxLength = 4000;

/** What the form offers in its selects. */
type Choices = {
  accounts: Pick<Account, "id" | "name">[];
  portfolios: Pick<Portfolio, "id" | "name" | "isActive" | "suitedProfiles">[];
  goals: FactFindGoal[];
  profile: string | null;
  given: AdviceRecordLine[];
  projections: ProjectionChoices;
};

/** AR13: a portfolio by its name with what the firm states for it. It says nothing about the customer's own profile. */
function portfolioText(portfolio: Choices["portfolios"][number]) {
  const stated =
    portfolio.suitedProfiles.length > 0
      ? `States: ${portfolio.suitedProfiles.map((profile) => profile.name).join(", ")}`
      : "States no risk profile";
  return `${portfolio.name}${portfolio.isActive ? "" : " (not active)"}. ${stated}`;
}

function RecommendationFields({
  number,
  item,
  read,
  taken,
  choices,
  onChange,
  onRemove,
}: {
  number: number;
  item: RecommendationDraft;
  /** The recommendation as it was read, for an account or a portfolio that is no longer offered. */
  read: AdviceRecord["recommendations"][number] | undefined;
  /** The accounts the other recommendations of the form name. */
  taken: string[];
  choices: Choices;
  onChange: (change: Partial<RecommendationDraft>) => void;
  onRemove: () => void;
}) {
  const id = `recommendation-${item.key}`;
  const isNew = item.account === newAccountValue;
  const accounts = [...choices.accounts];
  if (read?.account && !accounts.some((account) => account.id === read.account?.id)) {
    accounts.push(read.account);
  }
  const portfolios = choices.portfolios.filter((portfolio) => portfolio.isActive);
  if (read?.portfolio && namesPortfolio(read.action) && !portfolios.some((portfolio) => portfolio.id === read.portfolio?.id)) {
    portfolios.push({ ...read.portfolio, isActive: false });
  }
  const area = (name: "reasons" | "benefits" | "risks" | "alternatives" | "whatChanges" | "departureReason", label: string, hint?: string) => (
    <TextAreaField
      id={`${id}-${name}`}
      label={label}
      hint={hint}
      maxLength={textMaxLength}
      value={item[name]}
      onChange={(value) => onChange({ [name]: value })}
    />
  );

  return (
    <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
      <legend className="px-1 text-sm font-medium">{`Recommendation ${number}`}</legend>
      <FieldRow>
        <SelectField
          id={`${id}-account`}
          label="Account"
          value={item.account}
          onChange={(event) =>
            // AR13: a new account can only be assigned a portfolio.
            onChange(event.target.value === newAccountValue ? { account: newAccountValue, action: "Assign" } : { account: event.target.value })
          }
        >
          {accounts
            .filter((account) => account.id === item.account || !taken.includes(account.id))
            .map((account) => (
              <SelectItem key={account.id} value={account.id}>
                {account.name}
              </SelectItem>
            ))}
          <SelectItem value={newAccountValue}>{newAccount}</SelectItem>
        </SelectField>
        <SelectField id={`${id}-action`} label="What to do" value={item.action} onChange={(event) => onChange({ action: event.target.value })}>
          {actions
            .filter((action) => !isNew || action.value === "Assign")
            .map((action) => (
              <SelectItem key={action.value} value={action.value}>
                {action.label}
              </SelectItem>
            ))}
        </SelectField>
        <Button type="button" variant="outline" onClick={onRemove} aria-label={`Remove recommendation ${number}`}>
          Remove
        </Button>
      </FieldRow>
      {namesPortfolio(item.action) ? (
        <div className="flex flex-col gap-2">
          <p className="text-sm">
            {choices.profile ? `The customer's risk profile: ${choices.profile}.` : "The customer has no risk profile."}
          </p>
          <SelectField
            id={`${id}-portfolio`}
            width="full"
            label="Portfolio"
            value={item.portfolioId}
            onChange={(event) => onChange({ portfolioId: event.target.value })}
          >
            {portfolios.map((portfolio) => (
              <SelectItem key={portfolio.id} value={portfolio.id}>
                {portfolioText(portfolio)}
              </SelectItem>
            ))}
          </SelectField>
        </div>
      ) : null}
      {choices.goals.length > 0 ? (
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-sm font-medium">Serves the goals</legend>
          {choices.goals.map((goal) => (
            <ChoiceBox
              key={goal.id}
              id={`${id}-goal-${goal.id}`}
              label={goal.name}
              checked={item.goalIds.includes(goal.id)}
              onChange={(on) => onChange({ goalIds: toggle(item.goalIds, goal.id, on) })}
            />
          ))}
        </fieldset>
      ) : null}
      {area("reasons", "Why")}
      {area("benefits", "What it may bring")}
      {area("risks", "What can go wrong")}
      {area("alternatives", "What else was considered")}
      {changesPortfolio(item.action) ? area("whatChanges", "What the change means") : null}
      {area(
        "departureReason",
        "Why this portfolio, when your firm does not state it for the risk profile",
        "Asked for when your firm states the portfolio for other risk profiles, or for none.",
      )}
    </fieldset>
  );
}

function RecordForm({
  customerId,
  latest,
  read,
  replaces,
  choices,
}: {
  customerId: string;
  /** The record as it was read last; none for a new record. */
  latest: AdviceRecord | null;
  read: { isFetching: boolean; isError: boolean; refetch: () => unknown };
  replaces: string;
  choices: Choices;
}) {
  const navigate = useNavigate();
  const reportingCurrency = useAppSelector((state) => state.session.tenant?.reportingCurrency ?? "");
  const [create, creating] = useCreateAdviceRecordMutation();
  const [save, saving] = useSaveAdviceRecordMutation();
  // The version the person writes on. A later read takes its place only when they say so, so a save never carries the row
  // version of something they were not told about.
  const [record, setRecord] = useState(latest);
  const [draft, setDraft] = useState<RecordDraft>(() => (record ? draftOfRecord(record) : emptyRecord(replaces)));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);

  function change(patch: Partial<RecordDraft>) {
    setDraft((previous) => ({ ...previous, ...patch }));
  }

  function changeRecommendation(key: number, patch: Partial<RecommendationDraft>) {
    setDraft((previous) => ({
      ...previous,
      recommendations: previous.recommendations.map((item) => (item.key === key ? { ...item, ...patch } : item)),
    }));
  }

  function changeProjection(key: number, patch: Partial<ProjectionDraft>) {
    setDraft((previous) => ({
      ...previous,
      projections: previous.projections.map((item) => (item.key === key ? { ...item, ...patch } : item)),
    }));
  }

  /** AR15: after a 409, the version to write on is the other one, with what was typed or with what it holds. */
  function choose(next: (saved: AdviceRecord) => RecordDraft) {
    if (latest) {
      setRecord(latest);
      setDraft(next(latest));
      setProblems(noProblems);
      setConflict(false);
    }
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (conflict) {
      return;
    }
    if (!draft.projections.every(hasOnlyNumbers)) {
      // An amount that is no number has no place in the document: sent as nothing, it would be lost without a word.
      setProblems({ fields: { Projections: ["A projection holds something that is not a number."] }, general: [] });
      return;
    }
    setProblems(noProblems);
    const body = documentOf(
      draft,
      choices.goals.map((goal) => goal.id),
    );
    try {
      if (record) {
        await save({ customerId, recordId: record.id, body: { ...body, rowVersion: record.rowVersion } }).unwrap();
        void navigate(recordRoute(customerId, record.id));
      } else {
        const created = await create({ customerId, body }).unwrap();
        void navigate(recordRoute(customerId, created.id));
      }
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  // The earlier record this one names stays in the select when it is no longer in force; the page of the record says so.
  const earlier: { id: string; title: string; givenOn: string | null }[] = choices.given.filter((line) => !line.replaced);
  if (record?.replaces && !earlier.some((line) => line.id === record.replaces?.id)) {
    earlier.push(record.replaces);
  }
  const errors = problems.fields;
  return (
    <>
      {conflict ? (
        <SavedByAnother read={read} onLoad={() => choose(draftOfRecord)} onKeep={() => choose((saved) => draftOver(draft, saved))} />
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <div className="flex flex-col gap-1">
              <TextField
                id="record-title"
                width="long"
                label="Title"
                required
                maxLength={titleMaxLength}
                value={draft.title}
                onChange={(event) => change({ title: event.target.value })}
              />
              <Hint>The customer sees this.</Hint>
              <FieldMessages messages={errors.Title} />
            </div>
            <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
              <legend className="px-1 text-sm font-medium">Nature and scope</legend>
              <TextAreaField
                id="record-scope"
                label="What the advice covers"
                maxLength={textMaxLength}
                value={draft.scopeText}
                onChange={(scopeText) => change({ scopeText })}
              />
              <TextAreaField
                id="record-limits"
                label="What it does not cover, and what limits it"
                hint="For example the products or providers you are confined to, or that it rests on little information."
                maxLength={textMaxLength}
                value={draft.scopeLimits}
                onChange={(scopeLimits) => change({ scopeLimits })}
              />
              <TextField
                id="record-explained-on"
                width="short"
                type="date"
                label="Explained to the customer on"
                value={draft.explainedOn}
                onChange={(event) => change({ explainedOn: event.target.value })}
              />
              <FieldMessages messages={errors.Scope} />
            </fieldset>
            <div className="flex flex-col gap-3">
              <SelectField
                id="record-replaces"
                width="full"
                label="Replaces"
                value={draft.replaces}
                onChange={(event) => change({ replaces: event.target.value })}
              >
                <SelectItem value="">Nothing</SelectItem>
                {earlier.map((line) => (
                  <SelectItem key={line.id} value={line.id}>
                    {recordName(line)}
                  </SelectItem>
                ))}
              </SelectField>
              <FieldMessages messages={errors.Replaces} />
              {draft.replaces ? (
                <TextAreaField
                  id="record-change"
                  label="What this changes of the earlier advice"
                  maxLength={textMaxLength}
                  value={draft.changeFromEarlier}
                  messages={errors.ChangeFromEarlier}
                  onChange={(changeFromEarlier) => change({ changeFromEarlier })}
                />
              ) : (
                <FieldMessages messages={errors.ChangeFromEarlier} />
              )}
            </div>
            <div className="flex flex-col gap-3">
              <h3 className="text-sm font-medium">Recommendations</h3>
              <FieldMessages messages={errors.Recommendations} />
              {draft.recommendations.map((item, index) => (
                <RecommendationFields
                  key={item.key}
                  number={index + 1}
                  item={item}
                  read={record?.recommendations.find((stored) => stored.id === item.id)}
                  taken={draft.recommendations.filter((other) => other.key !== item.key).map((other) => other.account)}
                  choices={choices}
                  onChange={(patch) => changeRecommendation(item.key, patch)}
                  onRemove={() => change({ recommendations: draft.recommendations.filter((other) => other.key !== item.key) })}
                />
              ))}
              {draft.recommendations.length < maxRecommendations ? (
                <div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => change({ recommendations: [...draft.recommendations, newRecommendation()] })}
                  >
                    Add a recommendation
                  </Button>
                </div>
              ) : null}
            </div>
            <div className="flex flex-col gap-3">
              <h3 className="text-sm font-medium">Projections</h3>
              <FieldMessages messages={errors.Projections} />
              {draft.projections.map((item, index) => (
                <ProjectionFields
                  key={item.key}
                  customerId={customerId}
                  number={index + 1}
                  item={item}
                  stored={record?.projections.flatMap((stored) => stored.accounts) ?? []}
                  others={draft.projections.filter((other) => other.key !== item.key)}
                  choices={choices.projections}
                  onChange={(patch) => changeProjection(item.key, patch)}
                  onRemove={() => change({ projections: draft.projections.filter((other) => other.key !== item.key) })}
                />
              ))}
              {choices.goals.length === 0 ? <Muted>A projection is of a goal, and the fact find has none.</Muted> : null}
              {draft.projections.length < Math.min(maxProjections, choices.goals.length) ? (
                <div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => change({ projections: [...draft.projections, newProjection(reportingCurrency)] })}
                  >
                    Add a projection
                  </Button>
                </div>
              ) : null}
            </div>
            <TextAreaField
              id="record-other"
              label="Other advice"
              hint="Advice the platform cannot act on, such as money held elsewhere."
              maxLength={otherAdviceMaxLength}
              value={draft.otherAdvice}
              messages={errors.OtherAdvice}
              onChange={(otherAdvice) => change({ otherAdvice })}
            />
            <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
              <legend className="px-1 text-sm font-medium">{"Your firm's notes. The customer does not read these."}</legend>
              <TextAreaField
                id="record-conflicts"
                label="Conflicts of interest, and how the customer's interests came first"
                maxLength={textMaxLength}
                value={draft.conflicts}
                onChange={(conflicts) => change({ conflicts })}
              />
              <TextAreaField
                id="record-extra-care"
                label="Extra care taken"
                maxLength={textMaxLength}
                value={draft.extraCare}
                onChange={(extraCare) => change({ extraCare })}
              />
              <FieldMessages messages={errors.Conduct} />
            </fieldset>
            <GiveCloses customerId={customerId} replaces={draft.replaces || null} />
            <div className="flex flex-col gap-2">
              <FormActions>
                <Button type="submit" disabled={conflict || creating.isLoading || saving.isLoading}>
                  Save
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => void navigate(record ? recordRoute(customerId, record.id) : adviceRoute(customerId))}
                >
                  Cancel
                </Button>
              </FormActions>
              <Muted>You can save an unfinished record and give it later.</Muted>
            </div>
          </form>
        </CardContent>
      </Card>
    </>
  );
}

/** Reads what the form offers, and for an edit the record, each once more than any page before it did. */
function RecordFormReads({ customerId, recordId }: { customerId: string; recordId?: string }) {
  const [params] = useSearchParams();
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId ?? "");
  const fresh = { refetchOnMountOrArgChange: true };
  const record = useGetAdviceRecordQuery({ customerId, recordId: recordId ?? "" }, { ...fresh, skip: !recordId });
  const given = useGetCustomerAdviceRecordsQuery({ customerId, status: "Given" }, fresh);
  const factFind = useGetFactFindQuery(customerId, fresh);
  const riskProfile = useGetRiskProfileQuery(customerId, fresh);
  // A recommendation is for a Custodial account; a projection counts either custody mode (goal-projections R13).
  const accounts = useGetAccountsQuery({ customerId, status: "Open", pageSize: 100 });
  const portfolios = useGetPortfoliosQuery({ pageSize: 100 });
  const assumptions = useGetProjectionAssumptionsQuery(tenantId, { ...fresh, skip: !tenantId });
  const [started, setStarted] = useState(false);

  if (recordId && record.data && record.data.status !== "InPreparation") {
    return <Muted>This record was given and cannot be changed.</Muted>;
  }
  if (recordId && !record.data && isNotFound(record.error)) {
    return <Muted>Not found</Muted>;
  }
  const reads = [given, factFind, riskProfile, accounts, portfolios, assumptions, ...(recordId ? [record] : [])];
  if (reads.some((read) => read.isError && !read.data)) {
    return <Muted>What the form needs could not be read.</Muted>;
  }
  // From the reads this form sent, never from those a page left behind. Once it is open, a read that runs again, after a
  // conflict, does not take the form away.
  const ready = started || reads.every((read) => !read.isFetching);
  if (
    !ready ||
    !given.data ||
    !factFind.data ||
    !riskProfile.data ||
    !accounts.data ||
    !portfolios.data ||
    !assumptions.data ||
    (recordId && !record.data)
  ) {
    return <Muted>Loading…</Muted>;
  }
  if (!started) {
    setStarted(true);
  }
  const goals = factFind.data.goals?.items ?? [];
  const profile = riskProfile.data.current?.profile ?? null;
  return (
    <RecordForm
      customerId={customerId}
      latest={record.data ?? null}
      read={record}
      replaces={params.get("replaces") ?? ""}
      choices={{
        accounts: accounts.data.items.filter((account) => account.custodyMode === "Custodial"),
        portfolios: portfolios.data.items,
        goals,
        profile,
        given: given.data.items,
        projections: {
          goals,
          accounts: accounts.data.items,
          returns: assumptions.data.returns,
          profile,
          savingsPerYear: factFind.data.situation?.savingsPerYear ?? null,
        },
      }}
    />
  );
}

/**
 * adviser-portal-advice-records "The form of a record" (AR12 to AR15, AR29, AR30). It saves the whole document, and works out neither a
 * profile match nor what is still missing: the page that opens next reads both from the server.
 */
export function AdviceRecordFormPage() {
  const { id = "", recordId } = useParams();
  return (
    <Section title={recordId ? "Edit the advice record" : "New advice record"}>
      <WritersOnly>
        <RecordFormReads key={recordId ?? "new"} customerId={id} recordId={recordId} />
      </WritersOnly>
    </Section>
  );
}
