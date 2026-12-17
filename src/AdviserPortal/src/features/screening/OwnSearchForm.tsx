import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useGetCountriesQuery } from "@/features/countries/countriesApi";
import { noPerson, useGetDueDiligenceQuery } from "@/features/dueDiligence/dueDiligenceApi";
import { legalName } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useRecordOwnSearchMutation } from "@/features/screening/screeningApi";
import { hitKinds } from "@/features/screening/screeningLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { cn } from "cn";

const fieldNames = ["Searched", "SearchedOn", "Hits", "Party"];

/** R15: an own search has 0 to 20 entries. */
const maxEntries = 20;

/** Today's date of the browser: the server takes the day after the UTC day (due-diligence-evidence R25). */
function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

type Entry = { key: number; kind: string; name: string; listName: string; detail: string; dateOfBirth: string; country: string };

function blankEntry(key: number): Entry {
  return { key, kind: "", name: "", listName: "", detail: "", dateOfBirth: "", country: "" };
}

/**
 * adviser-portal-due-diligence-screening "The form of an own search": the statement of a person of the firm that they
 * searched for a party, with what they found. Each entry becomes a hit to decide. It returns to the Screening page.
 */
export function OwnSearchForm() {
  const { id = "", partyId = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  const holder = holdsCompliancePermissions(me);
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id || !holder, refetchOnMountOrArgChange: true });
  const countries = useGetCountriesQuery(undefined, { skip: !holder });
  const [recordOwnSearch, saving] = useRecordOwnSearchMutation();
  const [searched, setSearched] = useState("");
  const [searchedOn, setSearchedOn] = useState(today);
  const [entries, setEntries] = useState<Entry[]>([]);
  const [nextKey, setNextKey] = useState(1);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [stale, setStale] = useState(false);

  const page = dueDiligenceRoute(id, "/screening");
  if (!holder) {
    return <Navigate to={dueDiligenceRoute(id)} replace />;
  }
  if (record.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data) {
    return <Muted>Loading…</Muted>;
  }
  const party = record.data.parties.find((item) => item.id === partyId);
  if (!party) {
    return <Muted>Not found</Muted>;
  }

  const found = entries.length === 0 ? "nothing" : entries.length === 1 ? "1 entry" : `${entries.length} entries`;
  const person = party.person ?? noPerson;
  const born = person.dateOfBirth ? `, born ${person.dateOfBirth}` : "";
  const statement = `You are stating that you searched for ${legalName(person)}${born}, on ${searchedOn}, and found ${found}.`;

  function change(key: number, patch: Partial<Entry>) {
    setEntries(entries.map((entry) => (entry.key === key ? { ...entry, ...patch } : entry)));
  }

  function add() {
    setEntries([...entries, blankEntry(nextKey)]);
    setNextKey(nextKey + 1);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setStale(false);
    try {
      await recordOwnSearch({
        customerId: id,
        partyId,
        body: {
          searched: searched.trim(),
          searchedOn,
          hits: entries.map((entry) => ({
            kind: entry.kind,
            name: entry.name.trim(),
            listName: entry.listName.trim(),
            detail: entry.detail.trim(),
            dateOfBirth: entry.dateOfBirth || null,
            country: entry.country || null,
          })),
          rowVersion: record.data!.rowVersion,
        },
      }).unwrap();
      void navigate(page);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setStale(true);
        void record.refetch();
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Record an own search">
      {stale ? (
        <p className="text-sm text-status-attention-foreground">
          The record changed. Check the name and the date of birth below, then save again.
        </p>
      ) : null}
      <Messages messages={problems.general} />
      <FieldMessages messages={fields.Party} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <Field width="full">
              <FieldLabel htmlFor="screening-searched">What you searched</FieldLabel>
              <Textarea id="screening-searched" value={searched} maxLength={1000} onChange={(event) => setSearched(event.target.value)} />
              <p className="text-xs text-muted-foreground">The sources and the terms.</p>
              <FieldMessages messages={fields.Searched} />
            </Field>
            <TextField
              id="screening-searched-on"
              width="short"
              type="date"
              label="Searched on"
              value={searchedOn}
              onChange={(event) => setSearchedOn(event.target.value)}
            />
            <FieldMessages messages={fields.SearchedOn} />
            <div className="flex flex-col gap-3">
              <p className="text-sm font-medium">What you found</p>
              {entries.map((entry, index) => (
                <fieldset key={entry.key} className="flex flex-col gap-3 rounded-lg border p-3">
                  <legend className="px-1 text-sm font-medium">Entry {index + 1}</legend>
                  <p id={`screening-entry-${entry.key}-kind`} className="-mb-2 text-xs font-medium">
                    Kind
                  </p>
                  <div className="flex flex-wrap gap-4 text-sm" role="radiogroup" aria-labelledby={`screening-entry-${entry.key}-kind`}>
                    {hitKinds.map((kind) => (
                      <div key={kind.value} className="flex items-center gap-2">
                        <input
                          id={`screening-entry-${entry.key}-kind-${kind.value}`}
                          type="radio"
                          name={`screening-entry-${entry.key}-kind`}
                          className="size-4 accent-primary"
                          checked={entry.kind === kind.value}
                          onChange={() => change(entry.key, { kind: kind.value })}
                        />
                        <label htmlFor={`screening-entry-${entry.key}-kind-${kind.value}`}>{kind.label}</label>
                      </div>
                    ))}
                  </div>
                  <TextField
                    id={`screening-entry-${entry.key}-name`}
                    width="long"
                    label="Name"
                    value={entry.name}
                    maxLength={200}
                    onChange={(event) => change(entry.key, { name: event.target.value })}
                  />
                  <p className="-mt-2 text-xs text-muted-foreground">As the list or the source gives it.</p>
                  <TextField
                    id={`screening-entry-${entry.key}-list`}
                    width="long"
                    label="List or source"
                    value={entry.listName}
                    maxLength={200}
                    onChange={(event) => change(entry.key, { listName: event.target.value })}
                  />
                  <Field width="full">
                    <FieldLabel htmlFor={`screening-entry-${entry.key}-detail`}>What it says</FieldLabel>
                    <Textarea
                      id={`screening-entry-${entry.key}-detail`}
                      value={entry.detail}
                      maxLength={1000}
                      onChange={(event) => change(entry.key, { detail: event.target.value })}
                    />
                  </Field>
                  <TextField
                    id={`screening-entry-${entry.key}-born`}
                    width="short"
                    type="date"
                    label="Date of birth"
                    value={entry.dateOfBirth}
                    onChange={(event) => change(entry.key, { dateOfBirth: event.target.value })}
                  />
                  <SelectField
                    id={`screening-entry-${entry.key}-country`}
                    label="Country"
                    value={entry.country}
                    onChange={(event) => change(entry.key, { country: event.target.value })}
                  >
                    <SelectItem value="">None</SelectItem>
                    {(countries.data ?? []).map((country) => (
                      <SelectItem key={country.code} value={country.code}>
                        {country.name}
                      </SelectItem>
                    ))}
                  </SelectField>
                  <div>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => setEntries(entries.filter((other) => other.key !== entry.key))}
                    >
                      Remove
                    </Button>
                  </div>
                </fieldset>
              ))}
              {entries.length < maxEntries ? (
                <div>
                  <Button type="button" variant="outline" size="sm" onClick={add}>
                    Add an entry
                  </Button>
                </div>
              ) : null}
              <FieldMessages messages={fields.Hits} />
            </div>
            <p className="text-sm font-medium">{statement}</p>
            <p className="text-xs text-muted-foreground">
              The platform records your statement. It does not check that a search was made. Each entry becomes a hit to decide.
            </p>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={page} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
