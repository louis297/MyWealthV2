import { type FormEvent, useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, FieldRow, FormActions, Messages, Muted, recordLinkClass, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useGetCountriesQuery } from "@/features/countries/countriesApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useSaveDueDiligenceMutation,
  type DueDiligenceRecord,
  type Evidence,
  type SaveRecordBody,
} from "@/features/dueDiligence/dueDiligenceApi";
import {
  circumstancesOf,
  examinedSources,
  holderKindLabel,
  holderKinds,
  indicatorLabel,
  levelLabel,
  nomineeArrangement,
  personalAssetVehicle,
} from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { bodyFromRead } from "@/features/dueDiligence/recordWrite";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { cn } from "cn";

const fieldNames = [
  "FirstName",
  "MiddleNames",
  "FamilyName",
  "DateOfBirth",
  "Lines",
  "Country",
  "Purpose",
  "SourceOfFunds",
  "Amount",
  "Currency",
  "ExpectedActivity",
  "SourceOfWealth",
  "Circumstances",
  "Reason",
  "Examines",
  // adviser-portal-due-diligence-entities "The form of the record".
  "HolderKind",
  "LegalName",
  "LegalForm",
  "RegistrationNumber",
  "FormedOn",
  "Structure",
  "BeneficiaryClasses",
  "CharitableObjects",
  "RiskMitigated",
];

type Draft = {
  holderKind: string;
  firstName: string;
  middleNames: string;
  familyName: string;
  dateOfBirth: string;
  lines: string[];
  country: string;
  purpose: string;
  sourceOfFunds: string;
  amount: string;
  currency: string;
  expectedActivity: string;
  sourceOfWealth: string;
  level: string;
  circumstances: string[];
  reason: string;
  examines: string[];
  /** The particulars of an entity, for a company or a trust; the address is the one of `lines` and `country`. */
  legalName: string;
  legalForm: string;
  entityCountry: string;
  registrationNumber: string;
  formedOn: string;
  structure: string;
  beneficiaryClasses: string;
  charitableObjects: string;
  riskMitigated: string;
};

function draftOf(record: DueDiligenceRecord, defaultCurrency: string): Draft {
  const customer = record.parties.find((party) => party.role === "Customer");
  const person = customer?.person;
  const entity = customer?.entity;
  const address = person?.address ?? entity?.address ?? null;
  const lines = address?.lines ?? [];
  const deposits = record.relationship.expectedDeposits;
  return {
    holderKind: record.holderKind ?? "Individual",
    firstName: person?.firstName ?? "",
    middleNames: person?.middleNames ?? "",
    familyName: person?.familyName ?? "",
    dateOfBirth: person?.dateOfBirth ?? "",
    lines: [0, 1, 2, 3].map((index) => lines[index] ?? ""),
    country: address?.country ?? "",
    purpose: record.relationship.purpose ?? "",
    sourceOfFunds: record.relationship.sourceOfFunds ?? "",
    amount: deposits ? String(deposits.amount) : "",
    currency: deposits?.currency ?? defaultCurrency,
    expectedActivity: record.relationship.expectedActivity ?? "",
    sourceOfWealth: record.relationship.sourceOfWealth ?? "",
    level: record.level === "Enhanced" ? "Enhanced" : "Standard",
    circumstances: record.enhanced?.circumstances ?? [],
    reason: record.enhanced?.reason ?? "",
    examines: record.enhanced?.examines ?? [],
    legalName: entity?.legalName ?? "",
    legalForm: entity?.legalForm ?? "",
    entityCountry: entity?.country ?? "",
    registrationNumber: entity?.registrationNumber ?? "",
    formedOn: entity?.formedOn ?? "",
    structure: entity?.structure ?? "",
    beneficiaryClasses: entity?.beneficiaryClasses ?? "",
    charitableObjects: entity?.charitableObjects ?? "",
    riskMitigated: record.enhanced?.riskMitigated ?? "",
  };
}

/** The circumstances ticked that the kind of holder may have, in the order of the form. */
function offeredCircumstances(draft: Draft) {
  return inOrder(circumstancesOf(draft.holderKind), draft.circumstances);
}

/**
 * adviser-portal-due-diligence-entities "The level": the statement of a trust is taken while "A trust or another
 * vehicle for holding personal assets" is the one circumstance ticked (due-diligence-entities R27).
 */
function takesStatement(draft: Draft) {
  const ticked = offeredCircumstances(draft);
  return draft.holderKind === "Trust" && draft.level === "Enhanced" && ticked.length === 1 && ticked[0] === personalAssetVehicle.value;
}

/** The names of `all` that `chosen` holds, in the order of `all`: the order of the form. */
function inOrder(all: { value: string }[], chosen: string[]) {
  return all.map((item) => item.value).filter((value) => chosen.includes(value));
}

/** An input that is empty is sent as null. */
function text(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

/**
 * DD13: the whole document, with the id of the party the read returned, and the row version of the read. ED2: every
 * body carries `enhanced`, `null` at the standard level, and `relationship.sourceOfWealth`.
 * adviser-portal-due-diligence-entities "One write": the body is built from the read, and the form changes the kind, the
 * Customer entry, the relationship and the enhanced part; every related party is sent as it was read. The Customer
 * entry keeps its id and carries `person` for an individual and `entity` for a company or a trust (R8).
 */
function bodyOf(record: DueDiligenceRecord, draft: Draft): SaveRecordBody {
  const read = bodyFromRead(record);
  const partyId = record.parties.find((party) => party.role === "Customer")?.id;
  const lines = draft.lines.map((line) => line.trim()).filter((line) => line !== "");
  const address = lines.length === 0 && draft.country === "" ? null : { lines, country: draft.country || null };
  const amount = draft.amount.trim();
  const kind = draft.holderKind;
  const particulars =
    kind === "Individual"
      ? {
          person: {
            firstName: text(draft.firstName),
            middleNames: text(draft.middleNames),
            familyName: text(draft.familyName),
            dateOfBirth: text(draft.dateOfBirth),
            address,
          },
        }
      : {
          entity: {
            legalName: text(draft.legalName),
            legalForm: text(draft.legalForm),
            country: draft.entityCountry || null,
            registrationNumber: text(draft.registrationNumber),
            formedOn: text(draft.formedOn),
            address,
            structure: text(draft.structure),
            ...(kind === "Trust"
              ? { beneficiaryClasses: text(draft.beneficiaryClasses), charitableObjects: text(draft.charitableObjects) }
              : {}),
          },
        };
  return {
    ...read,
    holderKind: kind,
    parties: [
      { ...(partyId ? { id: partyId } : {}), role: "Customer", ...particulars },
      ...read.parties.filter((party) => party.role === "Related"),
    ],
    relationship: {
      purpose: text(draft.purpose),
      sourceOfFunds: text(draft.sourceOfFunds),
      expectedDeposits: amount === "" ? null : { amount: Number(amount), currency: draft.currency },
      expectedActivity: text(draft.expectedActivity),
      sourceOfWealth: text(draft.sourceOfWealth),
    },
    enhanced:
      draft.level === "Enhanced"
        ? {
            circumstances: offeredCircumstances(draft),
            reason: draft.reason.trim(),
            examines: inOrder(examinedSources, draft.examines),
            // R27: taken for a trust only; the field and what it held go with a second circumstance.
            ...(kind === "Trust" ? { riskMitigated: takesStatement(draft) ? text(draft.riskMitigated) : null } : {}),
          }
        : null,
  };
}

function TextAreaField({
  id,
  label,
  value,
  onChange,
  messages,
  maxLength,
  hint,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  messages?: string[];
  maxLength?: number;
  hint?: string;
}) {
  return (
    <Field width="full">
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Textarea id={id} value={value} maxLength={maxLength} onChange={(event) => onChange(event.target.value)} />
      {hint ? <p className="text-xs text-muted-foreground">{hint}</p> : null}
      <FieldMessages messages={messages} />
    </Field>
  );
}

/** A checkbox whose label may wrap. */
function ChoiceBox({
  id,
  label,
  checked,
  onChange,
}: {
  id: string;
  label: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
}) {
  return (
    <div className="flex items-start gap-2 text-sm">
      <input
        id={id}
        type="checkbox"
        className="mt-0.5 size-4 shrink-0 accent-primary"
        checked={checked}
        onChange={(event) => onChange(event.target.checked)}
      />
      <label htmlFor={id}>{label}</label>
    </div>
  );
}

function lowerFirst(text: string) {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

function toggle(list: string[], value: string, on: boolean) {
  return on ? [...list, value] : list.filter((item) => item !== value);
}

/** A verification in force of the Customer party names one of `particulars` in `verifies`. */
function customerCovered(record: DueDiligenceRecord, evidence: Evidence | undefined, particulars: string[]) {
  const partyId = record.parties.find((party) => party.role === "Customer")?.id;
  const party = evidence?.parties.find((item) => item.id === partyId);
  return (party?.verifications ?? []).some(
    (item) => !item.withdrawn && particulars.some((particular) => item.verifies.includes(particular)),
  );
}

/** A hint under a field. */
function Hint({ children }: { children: string }) {
  return <p className="text-xs text-muted-foreground">{children}</p>;
}

/** adviser-portal-due-diligence-enhanced "The indicators": facts, as lines of text, with no badge and no tone. */
function Indicators({ indicators }: { indicators: string[] }) {
  if (indicators.length === 0) {
    return null;
  }
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p>The platform holds:</p>
      <ul className="list-disc pl-5">
        {indicators.map((name) => (
          <li key={name}>{indicatorLabel(name)}</li>
        ))}
      </ul>
      <p className="text-muted-foreground">These are facts, not a decision. Your firm decides which level applies.</p>
    </div>
  );
}

type SetDraft = <K extends keyof Draft>(key: K, value: Draft[K]) => void;

/**
 * adviser-portal-due-diligence-entities "The entity": the particulars of a company or a trust, in the place of the name
 * and the date of birth. The address follows, with the lines and the country of a person, and then the structure.
 */
function EntityFields({
  draft,
  set,
  fields,
  countries,
  covered,
}: {
  draft: Draft;
  set: SetDraft;
  fields: Problems["fields"];
  countries: { code: string; name: string }[];
  covered: boolean;
}) {
  return (
    <>
      {covered ? (
        <p className="text-sm">
          Changing the legal name, the registration number, the legal form, the country, the day it was formed or the structure
          means it has to be verified again.
        </p>
      ) : null}
      <TextField id="dd-legal-name" width="long" label="Legal name" maxLength={200} value={draft.legalName} onChange={(event) => set("legalName", event.target.value)} />
      <FieldMessages messages={fields.LegalName} />
      <TextField id="dd-legal-form" width="long" label="Legal form" maxLength={200} value={draft.legalForm} onChange={(event) => set("legalForm", event.target.value)} />
      <Hint>What it is in law: New Zealand limited company, discretionary family trust.</Hint>
      <FieldMessages messages={fields.LegalForm} />
      <SelectField id="dd-entity-country" label="Formed under the law of" value={draft.entityCountry} onChange={(event) => set("entityCountry", event.target.value)}>
        <SelectItem value="">None</SelectItem>
        {countries.map((country) => (
          <SelectItem key={country.code} value={country.code}>
            {country.name}
          </SelectItem>
        ))}
      </SelectField>
      <FieldMessages messages={fields.Country} />
      <TextField
        id="dd-registration-number"
        width="standard"
        label="Registration number"
        maxLength={50}
        value={draft.registrationNumber}
        onChange={(event) => set("registrationNumber", event.target.value)}
      />
      <Hint>A company number or a New Zealand Business Number.</Hint>
      <FieldMessages messages={fields.RegistrationNumber} />
      <TextField id="dd-formed-on" width="short" label="Formed on" type="date" value={draft.formedOn} onChange={(event) => set("formedOn", event.target.value)} />
      <Hint>The day it was incorporated, or the day its deed was signed.</Hint>
      <FieldMessages messages={fields.FormedOn} />
    </>
  );
}

const closedSentence: Record<string, string> = {
  Submitted: "The record is submitted. Return it to preparation to change it.",
  Approved: "The record is approved. Start a change on the Due diligence tab.",
  Declined: "The record is declined. Start a change on the Due diligence tab.",
};

/**
 * adviser-portal-due-diligence "The form of the record": the particulars and the relationship of the current
 * submission, written whole with `PUT`. Nothing is required: a record is filled in over days.
 */
export function DueDiligenceRecordForm() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const tenant = useAppSelector((state) => state.session.tenant);
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const countries = useGetCountriesQuery();
  const currencies = useGetCurrenciesQuery();
  const [save, saving] = useSaveDueDiligenceMutation();
  const [draft, setDraft] = useState<Draft | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);

  useEffect(() => {
    if (record.data && draft === null) {
      setDraft(draftOf(record.data, tenant?.reportingCurrency ?? ""));
    }
  }, [record.data, draft, tenant]);

  const evidence = useGetEvidenceQuery(id, { skip: !id || !record.data || record.data.status === "None" });
  const tab = dueDiligenceRoute(id);
  const back = (
    <Link to={tab} className={recordLinkClass}>
      Back to Due diligence
    </Link>
  );

  if (record.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || draft === null) {
    return <Muted>Loading…</Muted>;
  }

  const current = record.data.submission?.status;
  if (current && closedSentence[current]) {
    return (
      <Section title="Edit the due diligence record">
        <p className="text-sm">{closedSentence[current]}</p>
        <p className="text-sm">{back}</p>
      </Section>
    );
  }

  const openedEnhanced = record.data.enhanced !== null;
  const enhanced = draft.level === "Enhanced";
  const customer = record.data.parties.find((party) => party.role === "Customer");
  const covered =
    customer !== undefined &&
    (!(customer.unverified ?? []).includes("Name") || !(customer.unverified ?? []).includes("DateOfBirth"));
  const isEntity = draft.holderKind !== "Individual";
  // adviser-portal-due-diligence-entities "The kind of holder": fixed once the record has a decision (R6).
  const decided = record.data.approved !== null || record.data.status === "Approved" || record.data.status === "Declined";
  const related = record.data.parties.filter((party) => party.role === "Related");
  const keepsPositions =
    draft.holderKind !== (record.data.holderKind ?? "Individual") && related.some((party) => (party.positions ?? []).length > 0);
  const hasNominee = related.some((party) =>
    (party.positions ?? []).some((position) => position === "NomineeDirector" || position === "NomineeShareholder"),
  );
  const kindAsks =
    draft.holderKind === "Trust"
      ? `A trust is prepared at the enhanced level, with the circumstance of ${lowerFirst(personalAssetVehicle.label)}. Until then the record cannot be submitted.`
      : draft.holderKind === "Company" && hasNominee
        ? `A company with a nominee is prepared at the enhanced level, with the circumstance of ${lowerFirst(nomineeArrangement.label)}. Until then the record cannot be submitted.`
        : null;

  function set<K extends keyof Draft>(key: K, value: Draft[K]) {
    setDraft((previous) => (previous ? { ...previous, [key]: value } : previous));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!record.data || !draft) {
      return;
    }
    setConflict(false);
    setProblems(noProblems);
    try {
      await save({ customerId: id, body: bodyOf(record.data, draft) }).unwrap();
      void navigate(tab);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Edit the due diligence record">
      {conflict ? <ConflictNotice /> : null}
      {problems.general.length > 0 ? (
        <div className="flex flex-col gap-2">
          <Messages messages={problems.general} />
          <p className="text-sm">{back}</p>
        </div>
      ) : null}
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            {decided ? (
              <div className="space-y-1">
                <p className="text-xs text-muted-foreground">Kind of holder</p>
                <p className="text-sm">{holderKindLabel(draft.holderKind)}</p>
                <p className="text-xs text-muted-foreground">
                  The kind cannot change once the record has a decision. A different holder is a different customer.
                </p>
              </div>
            ) : (
              <SelectField
                id="dd-holder-kind"
                width="standard"
                label="Kind of holder"
                value={draft.holderKind}
                onChange={(event) => set("holderKind", event.target.value)}
              >
                {holderKinds.map((kind) => (
                  <SelectItem key={kind.value} value={kind.value}>
                    {kind.label}
                  </SelectItem>
                ))}
              </SelectField>
            )}
            <FieldMessages messages={fields.HolderKind} />
            {keepsPositions ? (
              <p className="text-sm text-status-attention-foreground">
                The related parties keep their positions. Change them before you save, or the save is refused.
              </p>
            ) : null}
            {isEntity ? (
              <EntityFields
                draft={draft}
                set={set}
                fields={fields}
                countries={countries.data ?? []}
                covered={customerCovered(record.data, evidence.data, ["Name", "Structure"])}
              />
            ) : (
              <>
                {covered ? <p className="text-sm">Changing the name or the date of birth means it has to be verified again.</p> : null}
                <FieldRow>
                  <TextField id="dd-first-name" width="standard" label="First name" value={draft.firstName} onChange={(event) => set("firstName", event.target.value)} />
                  <TextField id="dd-middle-names" width="standard" label="Middle names" value={draft.middleNames} onChange={(event) => set("middleNames", event.target.value)} />
                  <TextField id="dd-family-name" width="standard" label="Family name" value={draft.familyName} onChange={(event) => set("familyName", event.target.value)} />
                </FieldRow>
                <FieldMessages messages={[...(fields.FirstName ?? []), ...(fields.MiddleNames ?? []), ...(fields.FamilyName ?? [])]} />
                <p className="text-xs text-muted-foreground">As the identity document shows it. A person with one name has it in Family name.</p>
                <TextField id="dd-date-of-birth" width="short" label="Date of birth" type="date" value={draft.dateOfBirth} onChange={(event) => set("dateOfBirth", event.target.value)} />
                <FieldMessages messages={fields.DateOfBirth} />
              </>
            )}
            {draft.lines.map((line, index) => (
              <TextField
                key={index}
                id={`dd-address-line-${index + 1}`}
                width="long"
                label={`Address line ${index + 1}`}
                value={line}
                onChange={(event) => set("lines", draft.lines.map((item, at) => (at === index ? event.target.value : item)))}
              />
            ))}
            <FieldMessages messages={fields.Lines} />
            <SelectField id="dd-country" label="Country" value={draft.country} onChange={(event) => set("country", event.target.value)}>
              <SelectItem value="">None</SelectItem>
              {(countries.data ?? []).map((country) => (
                <SelectItem key={country.code} value={country.code}>
                  {country.name}
                </SelectItem>
              ))}
            </SelectField>
            {isEntity ? null : <FieldMessages messages={fields.Country} />}
            {isEntity ? (
              <TextAreaField
                id="dd-structure"
                label="Ownership and control structure"
                value={draft.structure}
                maxLength={2000}
                onChange={(value) => set("structure", value)}
                hint="Who owns it, who controls it, and the powers that bind it."
                messages={fields.Structure}
              />
            ) : null}
            {draft.holderKind === "Trust" ? (
              <>
                <TextAreaField
                  id="dd-beneficiary-classes"
                  label="Classes of beneficiaries"
                  value={draft.beneficiaryClasses}
                  maxLength={2000}
                  onChange={(value) => set("beneficiaryClasses", value)}
                  hint="A description of each class or type of beneficiary."
                  messages={fields.BeneficiaryClasses}
                />
                <Hint>
                  A beneficiary your firm names is added as a related party with the position Beneficiary. The record takes named beneficiaries, classes, or both.
                </Hint>
                <TextAreaField
                  id="dd-charitable-objects"
                  label="Charitable objects"
                  value={draft.charitableObjects}
                  maxLength={2000}
                  onChange={(value) => set("charitableObjects", value)}
                  messages={fields.CharitableObjects}
                />
              </>
            ) : null}
            <TextAreaField id="dd-purpose" label="Purpose of the relationship" value={draft.purpose} onChange={(value) => set("purpose", value)} messages={fields.Purpose} />
            {customerCovered(record.data, evidence.data, ["SourceOfWealth", "SourceOfFunds"]) ? (
              <p className="text-sm">Changing the text of a source means it has to be verified again.</p>
            ) : null}
            <TextAreaField id="dd-source-of-funds" label="Source of funds" value={draft.sourceOfFunds} onChange={(value) => set("sourceOfFunds", value)} messages={fields.SourceOfFunds} />
            <TextAreaField id="dd-source-of-wealth" label="Source of wealth" value={draft.sourceOfWealth} onChange={(value) => set("sourceOfWealth", value)} messages={fields.SourceOfWealth} />
            <p className="text-xs text-muted-foreground">
              Source of funds: where the money the customer will pay in comes from. Source of wealth: where the whole of
              the customer&apos;s wealth comes from, and how it was acquired.
            </p>
            <FieldRow>
              <TextField id="dd-expected-deposits" width="short" label="Expected deposits in a year" inputMode="decimal" value={draft.amount} onChange={(event) => set("amount", event.target.value)} />
              <SelectField id="dd-currency" width="short" label="Currency" value={draft.currency} onChange={(event) => set("currency", event.target.value)}>
                {(currencies.data ?? []).map((currency) => (
                  <SelectItem key={currency.code} value={currency.code}>
                    {currency.code}
                  </SelectItem>
                ))}
              </SelectField>
            </FieldRow>
            <FieldMessages messages={[...(fields.Amount ?? []), ...(fields.Currency ?? [])]} />
            <TextAreaField id="dd-expected-activity" label="Expected activity" value={draft.expectedActivity} onChange={(value) => set("expectedActivity", value)} messages={fields.ExpectedActivity} />
            <section aria-labelledby="dd-level-heading" className="flex flex-col gap-4 border-t pt-4">
              <h3 id="dd-level-heading" className="text-sm font-semibold">
                Level of due diligence
              </h3>
              <Indicators indicators={record.data.indicators} />
              {kindAsks ? <p className="text-sm">{kindAsks}</p> : null}
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-2 text-sm font-medium">Level</legend>
                {["Standard", "Enhanced"].map((level) => (
                  <div key={level} className="flex items-center gap-2 text-sm">
                    <input
                      id={`dd-level-${level}`}
                      type="radio"
                      name="dd-level"
                      className="size-4 accent-primary"
                      checked={draft.level === level}
                      onChange={() => set("level", level)}
                    />
                    <label htmlFor={`dd-level-${level}`}>{levelLabel(level)}</label>
                  </div>
                ))}
                {openedEnhanced && !enhanced ? (
                  <p className="text-sm text-status-attention-foreground">
                    The enhanced part is removed when you save. The source of wealth, the documents and the verifications stay.
                  </p>
                ) : null}
              </fieldset>
              {enhanced ? (
                <>
                  <fieldset className="flex flex-col gap-2">
                    <legend className="mb-2 text-sm font-medium">Circumstances (required)</legend>
                    {circumstancesOf(draft.holderKind).map((item) => (
                      <ChoiceBox
                        key={item.value}
                        id={`dd-circumstance-${item.value}`}
                        label={item.label}
                        checked={draft.circumstances.includes(item.value)}
                        onChange={(on) => set("circumstances", toggle(draft.circumstances, item.value, on))}
                      />
                    ))}
                    <FieldMessages messages={fields.Circumstances} />
                  </fieldset>
                  {takesStatement(draft) ? (
                    <TextAreaField
                      id="dd-risk-mitigated"
                      label="Why your firm is satisfied without verifying the address and the source"
                      value={draft.riskMitigated}
                      maxLength={1000}
                      onChange={(value) => set("riskMitigated", value)}
                      hint="Leave this empty when your firm verifies the address and the source. With a text here, the record asks for no such verification. The sources are still stated."
                      messages={fields.RiskMitigated}
                    />
                  ) : null}
                  <TextAreaField
                    id="dd-enhanced-reason"
                    label="Why the enhanced level applies (required)"
                    value={draft.reason}
                    maxLength={1000}
                    onChange={(value) => set("reason", value)}
                    hint="Everyone who reads this record reads the reason. Do not write a suspicion here."
                    messages={fields.Reason}
                  />
                  <fieldset className="flex flex-col gap-2">
                    <legend className="mb-2 text-sm font-medium">What your firm examines (required)</legend>
                    {examinedSources.map((item) => (
                      <ChoiceBox
                        key={item.value}
                        id={`dd-examines-${item.value}`}
                        label={item.label}
                        checked={draft.examines.includes(item.value)}
                        onChange={(on) => set("examines", toggle(draft.examines, item.value, on))}
                      />
                    ))}
                    <p className="text-xs text-muted-foreground">
                      Each one you tick has to be stated above and verified before the record can be submitted. The address
                      has to be verified too.
                    </p>
                    <FieldMessages messages={fields.Examines} />
                  </fieldset>
                </>
              ) : null}
            </section>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={tab} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
            <p className="text-xs text-muted-foreground">You can save a part and add the rest later.</p>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
