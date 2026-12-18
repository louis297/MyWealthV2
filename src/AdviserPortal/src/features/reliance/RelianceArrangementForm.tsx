import { type FormEvent, useState } from "react";
import { Navigate, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, FormActions, Messages, Muted, Page, PageHeading, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useGetCountriesQuery } from "@/features/countries/countriesApi";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  useChangeRelianceArrangementMutation,
  useGetRelianceArrangementQuery,
  useRecordRelianceArrangementMutation,
  type RelianceArrangement,
} from "@/features/reliance/relianceApi";
import { bases, basisLabel } from "@/features/reliance/relianceLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";

const fieldNames = ["Direction", "Basis", "FirmName", "Country", "Registration", "AgreedOn", "Note"];

/** The two directions, in the words of the form. */
const formDirections = [
  { value: "Inward", label: "Your firm relies on this firm" },
  { value: "Outward", label: "This firm relies on your firm" },
];

function formDirectionLabel(direction: string) {
  return formDirections.find((item) => item.value === direction)?.label ?? direction;
}

/** Whose capacity the basis is (R7): the other firm's for an inward arrangement, your firm's for an outward one. */
function basisOwner(direction: string) {
  if (direction === "Inward") {
    return "The basis is that of the other firm, which does the due diligence.";
  }
  if (direction === "Outward") {
    return "The basis is that of your firm, which does the due diligence.";
  }
  return null;
}

/** adviser-portal-due-diligence-reliance "The form of an arrangement": under the form (R4). */
export const statesNothingChecked =
  "The platform keeps what you state here and checks none of it: not that the other firm is supervised, not that it consents, not that it can give its records. The firm that relies stays responsible for its own due diligence.";

type Draft = { direction: string; basis: string; firmName: string; country: string; registration: string; agreedOn: string; note: string };

function draftOf(arrangement?: RelianceArrangement): Draft {
  return {
    direction: arrangement?.direction ?? "",
    basis: arrangement?.basis ?? "",
    firmName: arrangement?.firmName ?? "",
    country: arrangement?.country ?? "",
    registration: arrangement?.registration ?? "",
    agreedOn: arrangement?.agreedOn ?? "",
    note: arrangement?.note ?? "",
  };
}

function ArrangementFields({ arrangement }: { arrangement?: RelianceArrangement }) {
  const navigate = useNavigate();
  const countries = useGetCountriesQuery();
  const [record, recording] = useRecordRelianceArrangementMutation();
  const [change, changing] = useChangeRelianceArrangementMutation();
  const [draft, setDraft] = useState<Draft>(() => draftOf(arrangement));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);
  const editing = arrangement !== undefined;
  const inward = draft.direction === "Inward";
  const overseas = draft.basis === "OverseasEquivalent";
  const offeredBases = bases.filter((item) => item.value !== "OverseasEquivalent" || draft.direction !== "Outward");
  const offeredCountries = (countries.data ?? []).filter((country) => !overseas || country.code !== "NZ");
  const basisSentence = bases.find((item) => item.value === draft.basis)?.sentence;

  function set<K extends keyof Draft>(key: K, value: Draft[K]) {
    setDraft((current) => {
      const next = { ...current, [key]: value };
      // An outward arrangement has no overseas equivalent, and an overseas equivalent is not resident in New Zealand.
      if (next.direction === "Outward" && next.basis === "OverseasEquivalent") {
        next.basis = "";
      }
      if (next.basis === "OverseasEquivalent" && next.country === "NZ") {
        next.country = "";
      }
      return next;
    });
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setConflict(false);
    const shared = {
      firmName: draft.firmName.trim(),
      country: draft.country,
      registration: draft.registration.trim() || null,
      agreedOn: draft.agreedOn,
      note: draft.note.trim() || null,
    };
    try {
      if (editing) {
        await change({ id: arrangement.id, body: { ...shared, rowVersion: arrangement.rowVersion } }).unwrap();
        navigate(`/reliance-arrangements/${arrangement.id}`);
      } else {
        const created = await record({ direction: draft.direction, basis: draft.basis, ...shared }).unwrap();
        navigate(`/reliance-arrangements/${created.id}`);
      }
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
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          {conflict ? <ConflictNotice /> : null}
          <Messages messages={problems.general} />
          {editing ? (
            <>
              <Muted>A verification and a file that named this arrangement before keep the firm name they were written with.</Muted>
              <div className="flex flex-col gap-1 text-sm">
                <p className="text-xs text-muted-foreground">Direction</p>
                <p>{formDirectionLabel(draft.direction)}</p>
              </div>
              <div className="flex flex-col gap-1 text-sm">
                <p className="text-xs text-muted-foreground">Basis</p>
                <p>{basisLabel(draft.basis)}</p>
                {basisSentence ? <p className="text-xs text-muted-foreground">{basisSentence}</p> : null}
              </div>
            </>
          ) : (
            <>
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-2 text-sm font-medium">Direction</legend>
                {formDirections.map((item) => (
                  <div key={item.value} className="flex items-center gap-2 text-sm">
                    <input
                      id={`reliance-direction-${item.value}`}
                      type="radio"
                      name="reliance-direction"
                      className="size-4 accent-primary"
                      checked={draft.direction === item.value}
                      onChange={() => set("direction", item.value)}
                    />
                    <label htmlFor={`reliance-direction-${item.value}`}>{item.label}</label>
                  </div>
                ))}
                <FieldMessages messages={fields.Direction} />
              </fieldset>
              <div className="flex flex-col gap-1">
                <SelectField id="reliance-basis" label="Basis" width="long" value={draft.basis} onChange={(event) => set("basis", event.target.value)}>
                  {offeredBases.map((item) => (
                    <SelectItem key={item.value} value={item.value}>
                      {item.label}
                    </SelectItem>
                  ))}
                </SelectField>
                {basisOwner(draft.direction) ? <p className="text-xs text-muted-foreground">{basisOwner(draft.direction)}</p> : null}
                {basisSentence ? <p className="text-xs text-muted-foreground">{basisSentence}</p> : null}
                <FieldMessages messages={fields.Basis} />
              </div>
            </>
          )}
          <div className="flex flex-col gap-1">
            <TextField id="reliance-firm-name" width="long" label="Firm name" maxLength={200} value={draft.firmName} onChange={(event) => set("firmName", event.target.value)} />
            <p className="text-xs text-muted-foreground">The legal name of the other firm.</p>
            <FieldMessages messages={fields.FirmName} />
          </div>
          <div className="flex flex-col gap-1">
            <SelectField id="reliance-country" label="Country" value={draft.country} onChange={(event) => set("country", event.target.value)}>
              {offeredCountries.map((country) => (
                <SelectItem key={country.code} value={country.code}>
                  {country.name}
                </SelectItem>
              ))}
            </SelectField>
            <p className="text-xs text-muted-foreground">Where the other firm is resident.</p>
            <FieldMessages messages={fields.Country} />
          </div>
          <div className="flex flex-col gap-1">
            <TextField id="reliance-registration" label="Registration" maxLength={100} value={draft.registration} onChange={(event) => set("registration", event.target.value)} />
            <p className="text-xs text-muted-foreground">A number of the other firm in a public register.</p>
            <FieldMessages messages={fields.Registration} />
          </div>
          <div className="flex flex-col gap-1">
            <TextField id="reliance-agreed-on" width="short" type="date" label="Agreed on" value={draft.agreedOn} onChange={(event) => set("agreedOn", event.target.value)} />
            <p className="text-xs text-muted-foreground">
              The day the firm that does the due diligence agreed to do it and to give what it holds; for an agent, the day it was authorised.
            </p>
            <FieldMessages messages={fields.AgreedOn} />
          </div>
          <Field width="full">
            <FieldLabel htmlFor="reliance-note">{inward ? "Note (required)" : "Note"}</FieldLabel>
            {inward ? <p className="text-xs text-muted-foreground">What your firm did to satisfy itself that it may rely on this firm.</p> : null}
            <Textarea id="reliance-note" value={draft.note} maxLength={2000} onChange={(event) => set("note", event.target.value)} />
            <FieldMessages messages={fields.Note} />
          </Field>
          <p className="text-xs text-muted-foreground">{statesNothingChecked}</p>
          <FormActions>
            <Button type="submit" disabled={recording.isLoading || changing.isLoading}>
              Save
            </Button>
            <Button type="button" variant="outline" onClick={() => navigate(editing ? `/reliance-arrangements/${arrangement.id}` : "/reliance-arrangements")}>
              Cancel
            </Button>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

function EditArrangement({ id }: { id: string }) {
  const read = useGetRelianceArrangementQuery(id, { refetchOnMountOrArgChange: true });
  if (read.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!read.data) {
    return <Muted>Loading…</Muted>;
  }
  if (read.data.status !== "InForce") {
    return <Navigate to={`/reliance-arrangements/${id}`} replace />;
  }
  return (
    <Page>
      <PageHeading title="Edit the arrangement" description={read.data.firmName} />
      <ArrangementFields arrangement={read.data} />
    </Page>
  );
}

/**
 * adviser-portal-due-diligence-reliance "The form of an arrangement": `/reliance-arrangements/new` and `…/:id/edit`, for
 * a holder of the compliance permissions. Any other caller is shown the list, or the page of the arrangement, and
 * sends no write.
 */
export function RelianceArrangementForm() {
  const { id } = useParams();
  const holder = useAppSelector((state) => holdsCompliancePermissions(state.session.currentUser));
  if (!holder) {
    return <Navigate to={id ? `/reliance-arrangements/${id}` : "/reliance-arrangements"} replace />;
  }
  if (id) {
    return <EditArrangement id={id} />;
  }
  return (
    <Page>
      <PageHeading title="New arrangement" />
      <ArrangementFields />
    </Page>
  );
}
