import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { ChoiceBox, text, TextAreaField } from "@/features/dueDiligence/formFields";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  type FundUpdateTexts,
  type FundUpdateTextsBody,
  useGetFundUpdateTextsQuery,
  useWriteFundUpdateTextsMutation,
} from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { atMost } from "@/features/fundUpdates/fundUpdateText";
import { KeyPersonnelFields, peopleDraft, peopleFieldNames, peopleOf, type PersonDraft } from "@/features/fundUpdates/KeyPersonnelFields";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { cn } from "cn";

type TextName = "schemeName" | "description" | "riskProfileUrl" | "offerRegisterUrl" | "currencyHedging" | "notes";

type TextsDraft = Record<TextName, string> & {
  people: PersonDraft[];
  statesRisk: boolean;
  category: string;
  basis: string;
  preparedUnderActStated: boolean;
};

/** The six texts, in the order of the form, each with what it is for and its limit (fund-update R4). */
const textFields: { name: TextName; server: string; label: string; most: number; hint: string; control: "line" | "area" | "address" }[] = [
  {
    name: "schemeName", server: "SchemeName", label: "Scheme", most: 200, control: "line",
    hint: "The name of the scheme the fund belongs to, as your firm's governing document names it.",
  },
  {
    name: "description", server: "Description", label: "Description", most: 1000, control: "area",
    hint: "A brief description of the fund and its investment objective.",
  },
  {
    name: "riskProfileUrl", server: "RiskProfileUrl", label: "Risk profile address", most: 300, control: "address",
    hint: "Where a person can work out their attitude to risk.",
  },
  {
    name: "offerRegisterUrl", server: "OfferRegisterUrl", label: "Offer register address", most: 300, control: "address",
    hint: "The address of the fund's entry in the offer register.",
  },
  { name: "currencyHedging", server: "CurrencyHedging", label: "Currency hedging", most: 500, control: "area", hint: "Printed only when you write it." },
  { name: "notes", server: "Notes", label: "Notes of your firm", most: 2000, control: "area", hint: "Printed after the notes that the platform adds." },
];

const fieldNames = [...textFields.map((field) => field.server), ...peopleFieldNames, "StatedRiskCategory.Category", "StatedRiskCategory.Basis"];

const draftOf = (texts: FundUpdateTexts): TextsDraft => ({
  schemeName: texts.schemeName ?? "",
  description: texts.description ?? "",
  riskProfileUrl: texts.riskProfileUrl ?? "",
  offerRegisterUrl: texts.offerRegisterUrl ?? "",
  currencyHedging: texts.currencyHedging ?? "",
  notes: texts.notes ?? "",
  people: peopleDraft(texts.keyPersonnel),
  statesRisk: texts.statedRiskCategory !== null,
  category: texts.statedRiskCategory ? String(texts.statedRiskCategory.category) : "",
  basis: texts.statedRiskCategory?.basis ?? "",
  preparedUnderActStated: texts.preparedUnderActStated,
});

const bodyOf = (draft: TextsDraft): FundUpdateTextsBody => ({
  schemeName: text(draft.schemeName),
  description: text(draft.description),
  riskProfileUrl: text(draft.riskProfileUrl),
  offerRegisterUrl: text(draft.offerRegisterUrl),
  currencyHedging: text(draft.currencyHedging),
  notes: text(draft.notes),
  keyPersonnel: peopleOf(draft.people),
  statedRiskCategory: draft.statesRisk ? { category: numberOf(draft.category), basis: text(draft.basis) } : null,
  preparedUnderActStated: draft.preparedUnderActStated,
});

/** The fields, filled from the record that was read. What the server refused is held by the page, over a form that may start again. */
function TextsForm({
  texts,
  problems,
  busy,
  onPlaces,
  send,
}: {
  texts: FundUpdateTexts;
  problems: Problems;
  busy: boolean;
  onPlaces: () => void;
  send: (body: FundUpdateTextsBody) => void;
}) {
  const { base } = useFundUpdatesPage();
  const [draft, setDraft] = useState(() => draftOf(texts));
  const set = (changes: Partial<TextsDraft>) => setDraft((current) => ({ ...current, ...changes }));

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    send(bodyOf(draft));
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-5" onSubmit={onSubmit} noValidate>
          {textFields.map(({ name, server, label, most, hint, control }) => (
            <FormPart
              key={name}
              messages={problems.fields[server]}
              hints={[hint, control === "address" ? "An https address, at most 300 characters." : atMost(most)]}
            >
              {control === "area" ? (
                <TextAreaField id={`texts-${name}`} label={label} maxLength={most} value={draft[name]} onChange={(value) => set({ [name]: value })} />
              ) : (
                <TextField
                  id={`texts-${name}`} width={control === "address" ? "full" : "long"} type={control === "address" ? "url" : "text"} label={label}
                  maxLength={most} value={draft[name]} onChange={(event) => set({ [name]: event.target.value })}
                />
              )}
            </FormPart>
          ))}
          <KeyPersonnelFields people={draft.people} problems={problems.fields} onChange={(people) => set({ people })} onPlaces={onPlaces} />
          <fieldset className="flex flex-col gap-3">
            <legend className="mb-2 text-sm font-medium">Risk category</legend>
            <ChoiceBox
              id="texts-states-risk" label="Our firm states the risk category itself" checked={draft.statesRisk}
              onChange={(statesRisk) => set({ statesRisk })}
            />
            {draft.statesRisk ? (
              <>
                <FormPart messages={problems.fields["StatedRiskCategory.Category"]} hints={["1 to 7."]}>
                  <SelectField id="texts-category" width="short" label="Category" value={draft.category} onChange={(event) => set({ category: event.target.value })}>
                    {["1", "2", "3", "4", "5", "6", "7"].map((category) => <SelectItem key={category} value={category}>{category}</SelectItem>)}
                  </SelectField>
                </FormPart>
                <FormPart messages={problems.fields["StatedRiskCategory.Basis"]} hints={[atMost(1000)]}>
                  <TextAreaField id="texts-basis" label="What it rests on" maxLength={1000} value={draft.basis} onChange={(basis) => set({ basis })} />
                </FormPart>
              </>
            ) : null}
            <p className="text-xs text-muted-foreground">
              A document then prints this category in the place of the one the platform works out, with your text as its note. It holds for
              every quarter end, also a past one, until you remove it here.
            </p>
          </fieldset>
          <fieldset className="flex flex-col gap-3">
            <legend className="mb-2 text-sm font-medium">Statement about the Act</legend>
            <ChoiceBox
              id="texts-act"
              label="Our firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013"
              checked={draft.preparedUnderActStated} onChange={(preparedUnderActStated) => set({ preparedUnderActStated })}
            />
            <p className="text-xs text-muted-foreground">
              With this ticked, each document says so in your firm&apos;s name. Without it, that sentence is left out. It is your firm&apos;s
              statement; the platform does not check it.
            </p>
          </fieldset>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={`${base}/texts`} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

function EditTexts() {
  const { fund, base } = useFundUpdatesPage();
  const navigate = useNavigate();
  const { data, isError, refetch } = useGetFundUpdateTextsQuery(fund.id, { refetchOnMountOrArgChange: true });
  const [write, { isLoading }] = useWriteFundUpdateTextsMutation();
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [changed, setChanged] = useState(false);

  async function send(texts: FundUpdateTexts, body: FundUpdateTextsBody) {
    setProblems(noProblems);
    setChanged(false);
    try {
      await write({ fundId: fund.id, body: texts.rowVersion === null ? body : { ...body, rowVersion: texts.rowVersion } }).unwrap();
      void navigate(`${base}/texts`);
    } catch (error: unknown) {
      const refused = isConflict(error) ? noProblems : problemsOf(error, fieldNames);
      setChanged(isConflict(error));
      setProblems(refused);
      // A refusal of no field is of the record as it is now: the fund was closed, or another person wrote the texts first.
      if (isConflict(error) || refused.general.length > 0) {
        void refetch();
      }
    }
  }

  if (!data) {
    return <Muted>{isError ? "The texts could not be read." : "Loading…"}</Muted>;
  }
  return (
    <Section title={data.rowVersion === null ? "Write the texts" : "Edit the texts"}>
      <Messages messages={changed ? ["Another person wrote the texts. They are shown as they are now."] : []} />
      <TextsForm
        key={data.rowVersion ?? "none"}
        texts={data}
        problems={problems}
        busy={isLoading}
        onPlaces={() =>
          setProblems(({ fields, general }) => ({
            general,
            fields: Object.fromEntries(Object.entries(fields).filter(([name]) => !name.startsWith("KeyPersonnel"))),
          }))}
        send={(body) => void send(data, body)}
      />
    </Section>
  );
}

/** adviser-portal-fund-update "Texts", the form (UP26, UP27). */
export function FundUpdateTextsFormPage() {
  const { fund, base } = useFundUpdatesPage();
  return fund.status === "Open" ? <EditTexts /> : <Navigate to={`${base}/texts`} replace />;
}
