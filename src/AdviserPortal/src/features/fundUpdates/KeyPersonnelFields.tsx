import { SegmentedField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { text } from "@/features/dueDiligence/formFields";
import { FieldMessages } from "@/features/dueDiligence/problems";
import type { KeyPerson } from "@/features/fundUpdates/fundUpdatesApi";
import { atMost } from "@/features/fundUpdates/fundUpdateText";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { utcDate } from "@/shared/time/days";

/** fund-update R6. */
const mostPeople = 5;

/** A person as typed. `key` keeps the fields of a person with that person when the order changes. */
export type PersonDraft = {
  key: number;
  name: string;
  position: string;
  positionSince: string;
  other: "None" | "Previous" | "Now";
  title: string;
  organisation: string;
  months: string;
};

const noPerson = { name: "", position: "", positionSince: "", other: "None", title: "", organisation: "", months: "" } as const;

export const peopleDraft = (people: KeyPerson[]): PersonDraft[] =>
  people.map(({ name, position, positionSince, otherPosition }, key) => ({
    ...noPerson, key, name, position, positionSince,
    ...(otherPosition
      ? {
          other: otherPosition.current ? "Now" as const : "Previous" as const,
          title: otherPosition.title,
          organisation: otherPosition.organisation,
          months: String(otherPosition.months),
        }
      : {}),
  }));

/** The people as a body has them. What is empty is sent as null, and the server says at the field what it asks. */
export const peopleOf = (people: PersonDraft[]) =>
  people.map(({ name, position, positionSince, other, title, organisation, months }) => ({
    name: text(name),
    position: text(position),
    positionSince: text(positionSince),
    otherPosition: other === "None"
      ? null
      : { title: text(title), organisation: text(organisation), months: numberOf(months), current: other === "Now" },
  }));

const fieldsOfPerson = ["Name", "Position", "PositionSince", "OtherPosition.Title", "OtherPosition.Organisation", "OtherPosition.Months"];

/** The names the server gives a 400 of the people: of the list, and of each field of a person by its place. */
export const peopleFieldNames = [
  "KeyPersonnel",
  ...Array.from({ length: mostPeople }, (_, place) => fieldsOfPerson.map((field) => `KeyPersonnel[${place}].${field}`)).flat(),
];

const otherPositions: { value: PersonDraft["other"]; label: string }[] = [
  { value: "None", label: "None" },
  { value: "Previous", label: "A previous position" },
  { value: "Now", label: "Another position held now" },
];

function PersonFields({
  person,
  messagesOf,
  onChange,
}: {
  person: PersonDraft;
  messagesOf: (field: string) => string[] | undefined;
  onChange: (changes: Partial<PersonDraft>) => void;
}) {
  const id = (field: string) => `person-${person.key}-${field}`;
  const field = (name: "name" | "position" | "title" | "organisation", label: string, server: string) => (
    <FormPart messages={messagesOf(server)} hints={[atMost(200)]}>
      <TextField id={id(name)} width="long" label={label} maxLength={200} value={person[name]} onChange={(event) => onChange({ [name]: event.target.value })} />
    </FormPart>
  );
  return (
    <>
      {field("name", "Name", "Name")}
      {field("position", "Position", "Position")}
      <FormPart messages={messagesOf("PositionSince")} hints={["Not after today."]}>
        <TextField
          id={id("since")} width="short" type="date" label="In the position since" max={utcDate()} value={person.positionSince}
          onChange={(event) => onChange({ positionSince: event.target.value })}
        />
      </FormPart>
      <SegmentedField
        id={id("other")} label="Previous or other position" value={person.other} options={otherPositions}
        onChange={(other) => onChange({ other: other as PersonDraft["other"] })}
      />
      {person.other === "None" ? null : (
        <>
          {field("title", "Title", "OtherPosition.Title")}
          {field("organisation", "Organisation", "OtherPosition.Organisation")}
          <FormPart messages={messagesOf("OtherPosition.Months")} hints={["A whole number, 0 to 1,200."]}>
            <TextField
              id={id("months")} width="short" label="Months" inputMode="numeric" value={person.months}
              onChange={(event) => onChange({ months: event.target.value })}
            />
          </FormPart>
        </>
      )}
    </>
  );
}

/** adviser-portal-fund-update "Texts" (UP26): the key personnel of the form, in the order in which a document prints them. */
export function KeyPersonnelFields({
  people,
  problems,
  onChange,
  onPlaces,
}: {
  people: PersonDraft[];
  problems: Record<string, string[]>;
  onChange: (people: PersonDraft[]) => void;
  /** A person has come, gone or moved: what the server said of a place is then of nobody. */
  onPlaces: () => void;
}) {
  function place(next: PersonDraft[]) {
    onPlaces();
    onChange(next);
  }

  function move(from: number, to: number) {
    const next = [...people];
    next.splice(to, 0, ...next.splice(from, 1));
    place(next);
  }

  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-2 text-sm font-medium">Key personnel</legend>
      <p className="text-xs text-muted-foreground">
        The people with the most impact on the investment decisions of the fund, as your firm judges it. They are printed in this order.
      </p>
      <FieldMessages messages={problems.KeyPersonnel} />
      {people.map((person, index) => (
        <fieldset key={person.key} className="flex flex-col gap-3 rounded-lg border p-3">
          <legend className="px-1 text-sm font-medium">{`Person ${index + 1}`}</legend>
          <PersonFields
            person={person}
            messagesOf={(field) => problems[`KeyPersonnel[${index}].${field}`]}
            onChange={(changes) => onChange(people.map((item) => (item.key === person.key ? { ...item, ...changes } : item)))}
          />
          <div className="flex flex-wrap gap-2">
            <Button type="button" size="sm" variant="outline" disabled={index === 0} onClick={() => move(index, index - 1)}>Move up</Button>
            <Button type="button" size="sm" variant="outline" disabled={index === people.length - 1} onClick={() => move(index, index + 1)}>
              Move down
            </Button>
            <Button type="button" size="sm" variant="outline" onClick={() => place(people.filter((item) => item.key !== person.key))}>Remove</Button>
          </div>
        </fieldset>
      ))}
      {people.length < mostPeople ? (
        <div>
          <Button
            type="button" size="sm" variant="outline"
            onClick={() => place([...people, { ...noPerson, key: Math.max(-1, ...people.map((person) => person.key)) + 1 }])}
          >
            Add a person
          </Button>
        </div>
      ) : null}
    </fieldset>
  );
}
