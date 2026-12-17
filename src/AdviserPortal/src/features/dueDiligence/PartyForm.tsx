import { type FormEvent, useEffect, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { ConflictNotice, FieldRow, FormActions, Messages, Muted, recordLinkClass, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useGetCountriesQuery } from "@/features/countries/countriesApi";
import {
  useGetDueDiligenceQuery,
  useSaveDueDiligenceMutation,
  type DueDiligenceRecord,
  type Party,
  type PartyBody,
} from "@/features/dueDiligence/dueDiligenceApi";
import { partyName, positionsByKind } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute, partyRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { ChoiceBox, closedSentence, Hint, inOrder, text, TextAreaField, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { bodyFromRead, maxParties, withRelated } from "@/features/dueDiligence/recordWrite";
import { cn } from "cn";

const fieldNames = [
  "FirstName",
  "MiddleNames",
  "FamilyName",
  "DateOfBirth",
  "Lines",
  "Country",
  "LegalName",
  "LegalForm",
  "RegistrationNumber",
  "FormedOn",
  "Structure",
  "Positions",
  "BeneficialOwner",
  "Authority",
  "HoldsLogin",
  "Note",
];

const owners = [
  { value: "Ownership", label: "Owns more than 25 %, directly or through others" },
  { value: "Control", label: "Has effective control, directly or through others" },
];

type Draft = {
  firstName: string;
  middleNames: string;
  familyName: string;
  dateOfBirth: string;
  legalName: string;
  legalForm: string;
  entityCountry: string;
  registrationNumber: string;
  formedOn: string;
  structure: string;
  lines: string[];
  country: string;
  positions: string[];
  beneficialOwner: string[];
  actsOnBehalf: boolean;
  authority: string;
  holdsLogin: boolean;
  note: string;
};

function draftOf(party: Party | undefined): Draft {
  const person = party?.person;
  const entity = party?.entity;
  const address = person?.address ?? entity?.address ?? null;
  return {
    firstName: person?.firstName ?? "",
    middleNames: person?.middleNames ?? "",
    familyName: person?.familyName ?? "",
    dateOfBirth: person?.dateOfBirth ?? "",
    legalName: entity?.legalName ?? "",
    legalForm: entity?.legalForm ?? "",
    entityCountry: entity?.country ?? "",
    registrationNumber: entity?.registrationNumber ?? "",
    formedOn: entity?.formedOn ?? "",
    structure: entity?.structure ?? "",
    lines: [0, 1, 2, 3].map((index) => address?.lines[index] ?? ""),
    country: address?.country ?? "",
    positions: party?.positions ?? [],
    beneficialOwner: party?.beneficialOwner ?? [],
    actsOnBehalf: party?.actsOnBehalf ?? false,
    authority: party?.authority ?? "",
    holdsLogin: party?.holdsLogin ?? false,
    note: party?.note ?? "",
  };
}

/**
 * The related entry of the write (due-diligence-entities R40, §4.5): the particulars of its kind and what it is to the
 * Customer. The authority goes with "Acts on behalf", and the login and the beneficial ownership are a person's.
 */
function entryOf(draft: Draft, isPerson: boolean, holderKind: string, partyId: string | undefined): PartyBody {
  const lines = draft.lines.map((line) => line.trim()).filter((line) => line !== "");
  const address = lines.length === 0 && draft.country === "" ? null : { lines, country: draft.country || null };
  const beneficialOwner = isPerson ? inOrder(owners, draft.beneficialOwner) : [];
  return {
    ...(partyId ? { id: partyId } : {}),
    role: "Related",
    ...(isPerson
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
          },
        }),
    positions: inOrder(positionsByKind[holderKind] ?? [], draft.positions),
    beneficialOwner: beneficialOwner.length > 0 ? beneficialOwner : null,
    actsOnBehalf: draft.actsOnBehalf,
    authority: draft.actsOnBehalf ? text(draft.authority) : null,
    holdsLogin: isPerson && draft.actsOnBehalf && draft.holdsLogin,
    note: text(draft.note),
  };
}

/** A sentence in the place of the form, with a link back to the tab. */
function Closed({ title, sentence, back }: { title: string; sentence: string; back: string }) {
  return (
    <Section title={title}>
      <p className="text-sm">{sentence}</p>
      <p className="text-sm">
        <Link to={back} className={recordLinkClass}>
          Back to Due diligence
        </Link>
      </p>
    </Section>
  );
}

/**
 * adviser-portal-due-diligence-entities "The form of a party": a new related party, of the kind in the address, or one
 * of the read, changed. It sends the whole document: every other party as it was read (R40).
 */
export function PartyForm() {
  const { id = "", partyId } = useParams();
  const [search] = useSearchParams();
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const countries = useGetCountriesQuery();
  const [save, saving] = useSaveDueDiligenceMutation();
  const [draft, setDraft] = useState<Draft | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);
  const party = partyId ? record.data?.parties.find((item) => item.id === partyId && item.role === "Related") : undefined;

  useEffect(() => {
    if (record.data && draft === null) {
      setDraft(draftOf(party));
    }
  }, [record.data, draft, party]);

  const tab = dueDiligenceRoute(id);
  if (record.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || draft === null) {
    return <Muted>Loading…</Muted>;
  }
  if (partyId && !party) {
    return <Muted>Not found</Muted>;
  }

  const data: DueDiligenceRecord = record.data;
  const isPerson = party ? party.kind === "Person" : search.get("kind") !== "entity";
  const title = party ? `Edit ${partyName(party)}` : isPerson ? "Add a person" : "Add an entity";
  const back = party ? partyRoute(id, party.id) : tab;
  if (data.status === "None") {
    return <Closed title={title} sentence="Record the particulars first." back={tab} />;
  }
  const current = data.submission?.status;
  if (current && closedSentence[current]) {
    return <Closed title={title} sentence={closedSentence[current]} back={tab} />;
  }
  if (!party && data.parties.length >= maxParties) {
    return <Closed title={title} sentence="A record holds at most 30 parties." back={tab} />;
  }

  const holderKind = data.holderKind ?? "Individual";
  const positions = positionsByKind[holderKind] ?? [];
  const nothing = draft.positions.length === 0 && (!isPerson || draft.beneficialOwner.length === 0) && !draft.actsOnBehalf;
  const loginHolder = data.parties.find((item) => item.holdsLogin && item.id !== party?.id);
  const takesLogin = isPerson && draft.actsOnBehalf && draft.holdsLogin;

  function set<K extends keyof Draft>(key: K, value: Draft[K]) {
    setDraft((previous) => (previous ? { ...previous, [key]: value } : previous));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!draft || nothing) {
      return;
    }
    setConflict(false);
    setProblems(noProblems);
    try {
      const body = withRelated(bodyFromRead(data), entryOf(draft, isPerson, holderKind, party?.id));
      await save({ customerId: id, body }).unwrap();
      void navigate(back);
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
    <Section title={title}>
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            {isPerson ? (
              <>
                <FieldRow>
                  <TextField id="party-first-name" width="standard" label="First name" value={draft.firstName} onChange={(event) => set("firstName", event.target.value)} />
                  <TextField id="party-middle-names" width="standard" label="Middle names" value={draft.middleNames} onChange={(event) => set("middleNames", event.target.value)} />
                  <TextField id="party-family-name" width="standard" label="Family name" value={draft.familyName} onChange={(event) => set("familyName", event.target.value)} />
                </FieldRow>
                <FieldMessages messages={[...(fields.FirstName ?? []), ...(fields.MiddleNames ?? []), ...(fields.FamilyName ?? [])]} />
                <Hint>As the identity document shows it. A person with one name has it in Family name.</Hint>
                <TextField id="party-date-of-birth" width="short" label="Date of birth" type="date" value={draft.dateOfBirth} onChange={(event) => set("dateOfBirth", event.target.value)} />
                <FieldMessages messages={fields.DateOfBirth} />
              </>
            ) : (
              <>
                <TextField id="party-legal-name" width="long" label="Legal name" maxLength={200} value={draft.legalName} onChange={(event) => set("legalName", event.target.value)} />
                <FieldMessages messages={fields.LegalName} />
                <TextField id="party-legal-form" width="long" label="Legal form" maxLength={200} value={draft.legalForm} onChange={(event) => set("legalForm", event.target.value)} />
                <Hint>What it is in law: New Zealand limited company, discretionary family trust.</Hint>
                <FieldMessages messages={fields.LegalForm} />
                <SelectField id="party-entity-country" label="Formed under the law of" value={draft.entityCountry} onChange={(event) => set("entityCountry", event.target.value)}>
                  <SelectItem value="">None</SelectItem>
                  {(countries.data ?? []).map((country) => (
                    <SelectItem key={country.code} value={country.code}>
                      {country.name}
                    </SelectItem>
                  ))}
                </SelectField>
                <FieldMessages messages={fields.Country} />
                <TextField
                  id="party-registration-number"
                  width="standard"
                  label="Registration number"
                  maxLength={50}
                  value={draft.registrationNumber}
                  onChange={(event) => set("registrationNumber", event.target.value)}
                />
                <Hint>A company number or a New Zealand Business Number.</Hint>
                <FieldMessages messages={fields.RegistrationNumber} />
                <TextField id="party-formed-on" width="short" label="Formed on" type="date" value={draft.formedOn} onChange={(event) => set("formedOn", event.target.value)} />
                <Hint>The day it was incorporated, or the day its deed was signed.</Hint>
                <FieldMessages messages={fields.FormedOn} />
              </>
            )}
            {draft.lines.map((line, index) => (
              <TextField
                key={index}
                id={`party-address-line-${index + 1}`}
                width="long"
                label={`Address line ${index + 1}`}
                value={line}
                onChange={(event) => set("lines", draft.lines.map((item, at) => (at === index ? event.target.value : item)))}
              />
            ))}
            <FieldMessages messages={fields.Lines} />
            <SelectField id="party-country" label="Country" value={draft.country} onChange={(event) => set("country", event.target.value)}>
              <SelectItem value="">None</SelectItem>
              {(countries.data ?? []).map((country) => (
                <SelectItem key={country.code} value={country.code}>
                  {country.name}
                </SelectItem>
              ))}
            </SelectField>
            {isPerson ? <FieldMessages messages={fields.Country} /> : null}
            {isPerson ? null : (
              <TextAreaField
                id="party-structure"
                label="Ownership and control structure"
                value={draft.structure}
                maxLength={2000}
                onChange={(value) => set("structure", value)}
                hint="Who owns it, who controls it, and the powers that bind it."
                messages={fields.Structure}
              />
            )}
            <section aria-labelledby="party-standing-heading" className="flex flex-col gap-4 border-t pt-4">
              <h3 id="party-standing-heading" className="text-sm font-semibold">
                What this party is to the customer
              </h3>
              <p className="text-sm">
                Your firm says what this party is. The platform works out no ownership and marks no one as a beneficial owner.
              </p>
              {positions.length > 0 ? (
                <fieldset className="flex flex-col gap-2">
                  <legend className="mb-2 text-sm font-medium">Positions</legend>
                  {positions.map((item) => (
                    <ChoiceBox
                      key={item.value}
                      id={`party-position-${item.value}`}
                      label={item.label}
                      checked={draft.positions.includes(item.value)}
                      onChange={(on) => set("positions", toggle(draft.positions, item.value, on))}
                    />
                  ))}
                  <FieldMessages messages={fields.Positions} />
                </fieldset>
              ) : null}
              {isPerson ? (
                <fieldset className="flex flex-col gap-2">
                  <legend className="mb-2 text-sm font-medium">Beneficial owner</legend>
                  {owners.map((item) => (
                    <ChoiceBox
                      key={item.value}
                      id={`party-owner-${item.value}`}
                      label={item.label}
                      checked={draft.beneficialOwner.includes(item.value)}
                      onChange={(on) => set("beneficialOwner", toggle(draft.beneficialOwner, item.value, on))}
                    />
                  ))}
                  <Hint>
                    A beneficial owner and a party that acts on behalf are under due diligence: the record asks for a date of birth and an address, a verification and, for a person, a screening. Any other party is named only.
                  </Hint>
                  <FieldMessages messages={fields.BeneficialOwner} />
                </fieldset>
              ) : null}
              <div className="flex flex-col gap-1">
                <ChoiceBox
                  id="party-acts-on-behalf"
                  label="Acts on behalf of the customer"
                  checked={draft.actsOnBehalf}
                  onChange={(on) => set("actsOnBehalf", on)}
                />
                <Hint>Gives instructions, signs, or uses the customer&apos;s login.</Hint>
              </div>
              {draft.actsOnBehalf ? (
                <>
                  <TextField id="party-authority" width="long" label="On what authority" maxLength={500} value={draft.authority} onChange={(event) => set("authority", event.target.value)} />
                  <Hint>Trustee under the deed. Enduring power of attorney of 3 March 2028.</Hint>
                  <FieldMessages messages={fields.Authority} />
                  {isPerson ? (
                    <>
                      <ChoiceBox
                        id="party-holds-login"
                        label="Holds the customer's login"
                        checked={draft.holdsLogin}
                        onChange={(on) => set("holdsLogin", on)}
                      />
                      {takesLogin && loginHolder ? (
                        <p className="text-sm text-status-attention-foreground">
                          {partyName(loginHolder)} holds the login now. Saving moves it to this person.
                        </p>
                      ) : null}
                      <FieldMessages messages={fields.HoldsLogin} />
                    </>
                  ) : null}
                </>
              ) : null}
              <TextAreaField
                id="party-note"
                label="Note"
                value={draft.note}
                maxLength={1000}
                onChange={(value) => set("note", value)}
                hint="The share held, the layers between, why a trustee has no control."
                messages={fields.Note}
              />
              <Hint>Everyone who reads this record reads the note. Do not write a suspicion here.</Hint>
            </section>
            {nothing ? (
              <p className="text-sm text-status-attention-foreground">
                A related party needs a position, a beneficial ownership or an authority to act.
              </p>
            ) : null}
            <FormActions>
              <Button type="submit" disabled={nothing || saving.isLoading}>
                Save
              </Button>
              <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
