import { type FormEvent, type ReactNode, useId, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FieldRow, FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Prose, today, WritersOnly } from "@/features/advice/adviceParts";
import { channels } from "@/features/advice/adviceRecordLabels";
import { Fold } from "@/features/advice/Fold";
import { StatementValues } from "@/features/disclosure/AdviserStatementParts";
import { disclosureRoute, NoAdviserStatement } from "@/features/disclosure/customerDisclosureParts";
import {
  type AdviserDisclosure,
  type CustomerDisclosures,
  type DisclosureStatement,
  useGetAdviserStatementQuery,
  useGetCustomerDisclosuresQuery,
  useGetDisclosureStatementQuery,
  useGetDisclosureStatementVersionQuery,
  useGetMyAdviserStatementQuery,
  useRecordDisclosureLineMutation,
} from "@/features/disclosure/disclosureApi";
import { byStage, givenOrState, sectionLabel, stageLabel } from "@/features/disclosure/disclosureLabels";
import { YesNoField } from "@/features/disclosure/YesNoField";
import { Hint, text, TextAreaField, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { roles } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** The keys of `errors` the form has a place for (advice-disclosure R18, R19). */
const fields = ["GivenOn", "Channel", "InWriting", "WrittenOffered", "StatementVersion", "Sections", "AdviserId", "AdviserVersion", "Note"];

const noteMaxLength = 1000;

type Draft = {
  givenOn: string;
  channel: string;
  inWriting: boolean | null;
  writtenOffered: boolean | null;
  statementVersion: number;
  sections: string[];
  adviser: boolean;
  adviserVersion: number;
  note: string;
};

/** What the page can see is missing. Every other check is the server's (DS21). */
function missingOf(draft: Draft): Record<string, string[]> {
  const missing: Record<string, string[]> = {};
  if (draft.givenOn === "") {
    missing.GivenOn = ["Enter the day."];
  }
  if (draft.channel === "") {
    missing.Channel = ["Choose how it was given."];
  }
  if (draft.inWriting === null) {
    missing.InWriting = ["Answer Yes or No."];
  }
  if (draft.inWriting === false && draft.writtenOffered === null) {
    missing.WrittenOffered = ["Answer Yes or No."];
  }
  if (draft.sections.length === 0 && !draft.adviser) {
    missing.Sections = ["Tick what the customer was given."];
  }
  return missing;
}

/** Something a person can tick, with what the platform knows of it beside it. The page ticks nothing itself (DS31). */
function Tick({
  label,
  beside,
  checked,
  onChange,
  children,
}: {
  label: string;
  beside?: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
  children?: ReactNode;
}) {
  const id = useId();
  return (
    <div data-tick className="flex flex-col gap-2">
      <div className="flex items-start gap-2 text-sm">
        <input
          id={id}
          type="checkbox"
          className="mt-0.5 size-4 shrink-0 accent-primary"
          checked={checked}
          aria-describedby={beside ? `${id}-beside` : undefined}
          onChange={(event) => onChange(event.target.checked)}
        />
        <div className="flex flex-wrap items-start gap-x-3 gap-y-1">
          <label htmlFor={id}>{label}</label>
          {beside ? (
            <span id={`${id}-beside`} className="text-muted-foreground">
              {beside}
            </span>
          ) : null}
        </div>
      </div>
      <div className="flex flex-col gap-2 pl-6">{children}</div>
    </div>
  );
}

/** The versions of the statement about the Adviser, read when a person opens them, with the call of the role (DS20). */
function AdviserVersions({
  adviser,
  value,
  onChange,
}: {
  adviser: AdviserDisclosure;
  value: number;
  onChange: (version: number) => void;
}) {
  const id = useId();
  const own = useAppSelector((state) => state.session.currentUser?.role) === roles.adviser;
  const mine = useGetMyAdviserStatementQuery(undefined, { skip: !own, refetchOnMountOrArgChange: true });
  const theirs = useGetAdviserStatementQuery({ adviserId: adviser.person.id }, { skip: own, refetchOnMountOrArgChange: true });
  const read = own ? mine : theirs;
  if (!read.data) {
    return <Muted>{read.isError ? "The versions could not be read." : "Loading…"}</Muted>;
  }
  return (
    <SelectField
      id={id}
      label={`Version of the statement about ${adviser.person.name}`}
      value={String(value)}
      onChange={(event) => onChange(Number(event.target.value))}
    >
      {read.data.versions.map((line) => (
        <SelectItem key={line.version} value={String(line.version)}>
          {`Version ${line.version}, written ${formatInstant(line.writtenAt)}`}
        </SelectItem>
      ))}
    </SelectField>
  );
}

/** The statement about the Adviser the Customer is assigned to now, the only one the form offers. */
function AdviserTick({
  adviser,
  draft,
  problems,
  onChange,
}: {
  adviser: AdviserDisclosure;
  draft: Draft;
  problems: Problems;
  onChange: (change: Partial<Draft>) => void;
}) {
  if (adviser.state === "NoStatement") {
    return <NoAdviserStatement person={adviser.person} />;
  }
  const current = draft.adviserVersion === adviser.version;
  return (
    <Tick
      label={`The statement about ${adviser.person.name}`}
      beside={current ? givenOrState(adviser) : `Version ${draft.adviserVersion}`}
      checked={draft.adviser}
      onChange={(on) => onChange({ adviser: on })}
    >
      {/* The read of the Customer holds the sentences of the current version only. */}
      {current ? (
        <Fold label="Read it">
          <StatementValues name={adviser.person.name} values={adviser} />
        </Fold>
      ) : null}
      {adviser.version > 1 ? (
        <Fold label="Another version">
          <AdviserVersions
            adviser={adviser}
            value={draft.adviserVersion}
            onChange={(version) => onChange({ adviserVersion: version })}
          />
        </Fold>
      ) : null}
      <FieldMessages messages={problems.fields.AdviserId} />
      <FieldMessages messages={problems.fields.AdviserVersion} />
    </Tick>
  );
}

/** The sections that have a text in the chosen version. */
function SectionTicks({
  read,
  statement,
  draft,
  onChange,
}: {
  read: CustomerDisclosures;
  statement: Pick<DisclosureStatement, "version" | "sections">;
  draft: Draft;
  onChange: (change: Partial<Draft>) => void;
}) {
  const written = statement.sections.filter((section) => section.text !== null);
  const current = statement.version === read.statementVersion;
  return byStage(written).map(({ stage, entries }) => (
    <fieldset key={stage} className="flex flex-col gap-3">
      <legend className="mb-3 text-sm font-medium">{stageLabel(stage)}</legend>
      {entries.map(({ section, text: words }) => {
        const state = current ? read.sections.find((entry) => entry.section === section) : undefined;
        return (
          <Tick
            key={`${statement.version}-${section}`}
            label={sectionLabel(section)}
            beside={state ? givenOrState(state) : undefined}
            checked={draft.sections.includes(section)}
            onChange={(on) => onChange({ sections: toggle(draft.sections, section, on) })}
          >
            <Fold label="Read the text">
              <Prose>{words ?? ""}</Prose>
              {section === "Fees" ? <Hint>The customer is shown the advisory fee rates of the day you enter.</Hint> : null}
            </Fold>
          </Tick>
        );
      })}
    </fieldset>
  ));
}

/** The form over the two reads it began with, so that nothing a colleague writes meanwhile moves what a person ticked. */
function LineForm({ customerId, read, current }: { customerId: string; read: CustomerDisclosures; current: DisclosureStatement }) {
  const navigate = useNavigate();
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId) ?? "";
  const [record, recording] = useRecordDisclosureLineMutation();
  const [draft, setDraft] = useState<Draft>(() => ({
    givenOn: today(),
    channel: "",
    inWriting: null,
    writtenOffered: null,
    statementVersion: current.version,
    sections: [],
    adviser: false,
    adviserVersion: read.adviser.version,
    note: "",
  }));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const earlier = useGetDisclosureStatementVersionQuery(
    { tenantId, number: draft.statementVersion },
    { skip: draft.statementVersion === current.version },
  );
  const statement = draft.statementVersion === current.version ? current : earlier.currentData;
  const withText = statement?.sections.filter((section) => section.text !== null).map((section) => section.section);
  if (withText && draft.sections.some((section) => !withText.includes(section))) {
    // DS19: a section with no text in the chosen version keeps no tick, also when the first version is chosen again.
    setDraft({ ...draft, sections: draft.sections.filter((section) => withText.includes(section)) });
  }
  const back = disclosureRoute(customerId);

  function change(part: Partial<Draft>) {
    setDraft((now) => ({ ...now, ...part }));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const missing = missingOf(draft);
    if (Object.keys(missing).length > 0 || !withText) {
      setProblems({ fields: missing, general: [] });
      return;
    }
    setProblems(noProblems);
    try {
      await record({
        customerId,
        body: {
          givenOn: draft.givenOn,
          channel: draft.channel,
          inWriting: draft.inWriting === true,
          writtenOffered: draft.inWriting ? null : draft.writtenOffered,
          statementVersion: draft.sections.length > 0 ? draft.statementVersion : null,
          sections: withText.filter((section) => draft.sections.includes(section)),
          adviserId: draft.adviser ? read.adviser.person.id : null,
          adviserVersion: draft.adviser ? draft.adviserVersion : null,
          note: text(draft.note),
        },
      }).unwrap();
      void navigate(back);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fields));
    }
  }

  return (
    <Section title="Record a disclosure">
      <Muted>
        Record what the customer was really given, on the day they were given it. The platform sends nothing: recording a
        line gives the customer nothing.
      </Muted>
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-6" noValidate onSubmit={(event) => void onSubmit(event)}>
            <div className="flex flex-col gap-2">
              <FieldRow>
                <TextField
                  id="disclosure-given-on"
                  type="date"
                  width="short"
                  label="Given to the customer on"
                  value={draft.givenOn}
                  onChange={(event) => change({ givenOn: event.target.value })}
                />
                <SelectField
                  id="disclosure-channel"
                  label="How"
                  value={draft.channel}
                  onChange={(event) => change({ channel: event.target.value })}
                >
                  {channels.map((channel) => (
                    <SelectItem key={channel.value} value={channel.value}>
                      {channel.label}
                    </SelectItem>
                  ))}
                </SelectField>
              </FieldRow>
              <FieldMessages messages={problems.fields.GivenOn} />
              <FieldMessages messages={problems.fields.Channel} />
            </div>

            <div className="flex flex-col gap-4">
              <YesNoField
                question="Was it given in writing?"
                hint="On paper, in an email or as a file."
                value={draft.inWriting}
                messages={problems.fields.InWriting}
                onChange={(inWriting) => change({ inWriting, ...(inWriting ? { writtenOffered: null } : {}) })}
              />
              {draft.inWriting === false ? (
                <YesNoField
                  question="Was the customer told that it is available in writing on request?"
                  value={draft.writtenOffered}
                  messages={problems.fields.WrittenOffered}
                  onChange={(writtenOffered) => change({ writtenOffered })}
                />
              ) : (
                <FieldMessages messages={problems.fields.WrittenOffered} />
              )}
              <Hint>The platform refuses nothing because of either answer. It keeps what you state.</Hint>
            </div>

            {current.versions.length > 1 ? (
              <div className="flex flex-col gap-2">
                <SelectField
                  id="disclosure-statement-version"
                  label="Version of your firm's statement"
                  width="long"
                  value={String(draft.statementVersion)}
                  onChange={(event) => change({ statementVersion: Number(event.target.value) })}
                >
                  {current.versions.map((line) => (
                    <SelectItem key={line.version} value={String(line.version)}>
                      {`Version ${line.version}, written ${formatInstant(line.writtenAt)}`}
                    </SelectItem>
                  ))}
                </SelectField>
                <Hint>Choose the version the customer was given.</Hint>
              </div>
            ) : null}
            <FieldMessages messages={problems.fields.StatementVersion} />

            <FieldMessages messages={problems.fields.Sections} />
            {current.version === 0 ? (
              <Muted>Your firm has no disclosure statement yet.</Muted>
            ) : statement ? (
              <SectionTicks read={read} statement={statement} draft={draft} onChange={change} />
            ) : (
              <Muted>{earlier.isError ? "The version could not be read." : "Loading…"}</Muted>
            )}
            <AdviserTick adviser={read.adviser} draft={draft} problems={problems} onChange={change} />

            <TextAreaField
              id="disclosure-note"
              label="Note"
              hint="For example that a change was explained in words. The customer does not read this note."
              maxLength={noteMaxLength}
              value={draft.note}
              messages={problems.fields.Note}
              onChange={(note) => change({ note })}
            />

            <Muted>
              A line cannot be changed after it is recorded: a wrong one is withdrawn and recorded again. The customer reads
              the line in their portal, with the texts of the version you name.
            </Muted>
            <FormActions>
              <Button type="submit" disabled={recording.isLoading || !statement}>
                Record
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

function StartOfForm({ customerId }: { customerId: string }) {
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId) ?? "";
  const disclosures = useGetCustomerDisclosuresQuery({ customerId }, { refetchOnMountOrArgChange: true });
  const statement = useGetDisclosureStatementQuery({ tenantId }, { skip: !tenantId, refetchOnMountOrArgChange: true });
  // The two reads of this visit, not what is still in the cache.
  const [start, setStart] = useState<{ read: CustomerDisclosures; current: DisclosureStatement } | null>(null);
  if (!start && disclosures.data && !disclosures.isFetching && statement.data && !statement.isFetching) {
    setStart({ read: disclosures.data, current: statement.data });
  }

  if (!start) {
    const failed = disclosures.isError
      ? "The disclosure of this customer could not be read."
      : statement.isError
        ? "The disclosure statement could not be read."
        : null;
    return <Muted>{failed ?? "Loading…"}</Muted>;
  }
  return <LineForm customerId={customerId} read={start.read} current={start.current} />;
}

/**
 * adviser-portal-disclosure "The form of a disclosure line" (DS18 to DS22): what a person of the firm states that the
 * Customer was given. What was typed is held here and nowhere else (DS32).
 */
export function DisclosureLineFormPage() {
  const { id = "" } = useParams();
  return (
    <WritersOnly>
      <StartOfForm customerId={id} />
    </WritersOnly>
  );
}
