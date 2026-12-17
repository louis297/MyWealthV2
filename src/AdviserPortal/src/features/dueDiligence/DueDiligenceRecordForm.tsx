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
  useSaveDueDiligenceMutation,
  type DueDiligenceRecord,
  type SaveRecordBody,
} from "@/features/dueDiligence/dueDiligenceApi";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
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
];

type Draft = {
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
};

function draftOf(record: DueDiligenceRecord, defaultCurrency: string): Draft {
  const person = record.parties[0]?.person;
  const lines = person?.address?.lines ?? [];
  const deposits = record.relationship.expectedDeposits;
  return {
    firstName: person?.firstName ?? "",
    middleNames: person?.middleNames ?? "",
    familyName: person?.familyName ?? "",
    dateOfBirth: person?.dateOfBirth ?? "",
    lines: [0, 1, 2, 3].map((index) => lines[index] ?? ""),
    country: person?.address?.country ?? "",
    purpose: record.relationship.purpose ?? "",
    sourceOfFunds: record.relationship.sourceOfFunds ?? "",
    amount: deposits ? String(deposits.amount) : "",
    currency: deposits?.currency ?? defaultCurrency,
    expectedActivity: record.relationship.expectedActivity ?? "",
  };
}

/** An input that is empty is sent as null. */
function text(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

/** DD13: the whole document, with the id of the party the read returned, and the row version of the read. */
function bodyOf(record: DueDiligenceRecord, draft: Draft): SaveRecordBody {
  const partyId = record.parties[0]?.id;
  const lines = draft.lines.map((line) => line.trim()).filter((line) => line !== "");
  const amount = draft.amount.trim();
  return {
    holderKind: "Individual",
    parties: [
      {
        ...(partyId ? { id: partyId } : {}),
        role: "Customer",
        person: {
          firstName: text(draft.firstName),
          middleNames: text(draft.middleNames),
          familyName: text(draft.familyName),
          dateOfBirth: text(draft.dateOfBirth),
          address: lines.length === 0 && draft.country === "" ? null : { lines, country: draft.country || null },
        },
      },
    ],
    relationship: {
      purpose: text(draft.purpose),
      sourceOfFunds: text(draft.sourceOfFunds),
      expectedDeposits: amount === "" ? null : { amount: Number(amount), currency: draft.currency },
      expectedActivity: text(draft.expectedActivity),
      sourceOfWealth: null,
    },
    enhanced: null,
    rowVersion: record.rowVersion,
  };
}

function TextAreaField({
  id,
  label,
  value,
  onChange,
  messages,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  messages?: string[];
}) {
  return (
    <Field width="full">
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Textarea id={id} value={value} onChange={(event) => onChange(event.target.value)} />
      <FieldMessages messages={messages} />
    </Field>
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

  const covered = record.data.parties.some(
    (party) => !(party.unverified ?? []).includes("Name") || !(party.unverified ?? []).includes("DateOfBirth"),
  );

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
            <div className="space-y-1">
              <p className="text-xs text-muted-foreground">Kind of holder</p>
              <p className="text-sm">Individual</p>
            </div>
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
            <FieldMessages messages={fields.Country} />
            <TextAreaField id="dd-purpose" label="Purpose of the relationship" value={draft.purpose} onChange={(value) => set("purpose", value)} messages={fields.Purpose} />
            <TextAreaField id="dd-source-of-funds" label="Source of funds" value={draft.sourceOfFunds} onChange={(value) => set("sourceOfFunds", value)} messages={fields.SourceOfFunds} />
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
