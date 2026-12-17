import { Fragment, useState, type ReactNode } from "react";
import { Link, Navigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, FormActions, Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { noPerson, useGetDueDiligenceQuery, type DueDiligenceRecord, type Party } from "@/features/dueDiligence/dueDiligenceApi";
import { legalName, partyName as partyNameOf } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { isConflict, problemsOf } from "@/features/dueDiligence/problems";
import { HitActions } from "@/features/screening/HitActions";
import {
  useGetScreeningQuery,
  useGetScreeningsQuery,
  useRequestScreeningMutation,
  type ScreeningHit,
  type ScreeningItem,
  type ScreeningParty,
  type ScreeningRead,
  type ScreeningResult,
} from "@/features/screening/screeningApi";
import {
  failureLabel,
  hitActionLabel,
  hitKindLabel,
  hitStatus,
  screeningKindLabel,
  triggerLabel,
} from "@/features/screening/screeningLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** DB5: the reads are read again each time the page is opened. */
const fresh = { refetchOnMountOrArgChange: true } as const;

/** The first letter in lower case, for a word that goes inside a sentence. */
function lower(text: string) {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

/** The name of a party, from the staff read, found by its id (the screening read gives parties by id). */
function partyName(record: DueDiligenceRecord, partyId: string) {
  const party = record.parties.find((item) => item.id === partyId);
  return party ? partyNameOf(party) : "A party";
}

/** The name and the date of birth a screening kept. */
function screenedAs(item: ScreeningItem) {
  return `${legalName(item.screened)}, born ${item.screened.dateOfBirth}`;
}

/**
 * adviser-portal-due-diligence-screening "The Screening page": the provider, one block for each party with its hits,
 * and every screening of the record. For a holder of the compliance permissions; anyone else sees the tab (PS6).
 */
export function ScreeningPage() {
  const { id = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  const holder = holdsCompliancePermissions(me);
  const record = useGetDueDiligenceQuery(id, { skip: !id || !holder, ...fresh });
  const screening = useGetScreeningQuery(id, { skip: !id || !holder, ...fresh });

  if (!holder) {
    return <Navigate to={dueDiligenceRoute(id)} replace />;
  }
  if (record.isError || screening.isError) {
    return <Muted>The screening could not be read.</Muted>;
  }
  if (!record.data || !screening.data) {
    return <Muted>Loading…</Muted>;
  }

  return (
    <div className="flex flex-col gap-6">
      <ProviderSection read={screening.data} />
      {screening.data.parties.map((party) => (
        <PartySection
          key={party.id}
          customerId={id}
          record={record.data!}
          party={party}
          hasProvider={screening.data!.provider !== null}
          refetch={screening.refetch}
          refetchRecord={record.refetch}
        />
      ))}
      <AllScreenings customerId={id} record={record.data} />
    </div>
  );
}

/** "The provider": the settings of the firm, which a SystemAdmin writes. */
function ProviderSection({ read }: { read: ScreeningRead }) {
  const provider = read.provider;
  return (
    <Section title="Provider">
      <Card>
        <CardContent className="flex flex-col gap-1 text-sm">
          <p>
            {provider
              ? provider.countryName
                ? `Provider: ${provider.connection}. It holds what it is sent in ${provider.countryName}.`
                : `Provider: ${provider.connection}.`
              : "Your firm has no screening provider. Record your own search for each party."}
          </p>
          <p>{read.approvalWaits ? "An approval waits for a screening answer." : "An approval may come before the screening answer."}</p>
          <p>
            {read.repeatDays
              ? `An approved record is screened again every ${read.repeatDays} days.`
              : "An approved record is not screened again by itself."}
          </p>
          <p>What is sent: the name and the date of birth of each party. Nothing else.</p>
          <p className="text-muted-foreground">A SystemAdmin writes these settings for your firm.</p>
        </CardContent>
      </Card>
    </Section>
  );
}

/** The hits of a party that are not decided (R25). */
function toDecide(hits: ScreeningHit[]) {
  return hits.filter((item) => item.status === "Open" || item.status === "NotAMatchProposed").length;
}

/** The row State of a party: the first that applies. */
function partyState(party: ScreeningParty) {
  if (party.screened) {
    return "Screened";
  }
  const open = toDecide(party.hits);
  if (open > 0) {
    return open === 1 ? "1 hit to decide" : `${open} hits to decide`;
  }
  if (party.pending) {
    return "Waiting for an answer";
  }
  return "No screening covers the name and the date of birth on the record.";
}

/** A row of a party block: a label and what it says. */
function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="grid gap-1 text-sm sm:grid-cols-[12rem_1fr]">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="min-w-0 break-words">{children}</dd>
    </div>
  );
}

/** "A party": what was screened, what came back, what waits, and its hits. */
function PartySection({
  customerId,
  record,
  party,
  hasProvider,
  refetch,
  refetchRecord,
}: {
  customerId: string;
  record: DueDiligenceRecord;
  party: ScreeningParty;
  hasProvider: boolean;
  refetch: () => unknown;
  refetchRecord: () => unknown;
}) {
  const recordParty = record.parties.find((item) => item.id === party.id);
  const name = partyName(record, party.id);
  const covering = party.covering;
  const pending = party.pending;
  const [request, requesting] = useRequestScreeningMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);
  // R10: a party with no family name or no date of birth is not screened.
  const screenable = recordParty?.person?.familyName && recordParty.person.dateOfBirth ? recordParty.person : null;

  async function askAgain() {
    if (!screenable || !window.confirm(`A new screening of ${legalName(screenable)}, born ${screenable.dateOfBirth}, is sent to the provider.`)) {
      return;
    }
    setMessages([]);
    setConflict(false);
    try {
      await request({ customerId, partyId: party.id, rowVersion: record.rowVersion }).unwrap();
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
        void refetchRecord();
        void refetch();
      } else {
        setMessages(problemsOf(error).general);
      }
    }
  }

  return (
    <Section title={name}>
      <Card>
        <CardContent className="flex flex-col gap-4">
          {conflict ? <ConflictNotice /> : null}
          <Messages messages={messages} />
          <dl className="flex flex-col gap-2">
            <Row label="State">{partyState(party)}</Row>
            {party.underDueDiligence ? null : (
              <Row label="Under due diligence">Not under due diligence. The platform screens this party only when a person asks.</Row>
            )}
            {covering ? (
              <Row label="The screening that covers">
                <span className="block">Screened as {screenedAs(covering)}.</span>
                {covering.kind === "OwnSearch" ? (
                  <>
                    <span className="block">
                      Own search by {covering.searchedBy?.name} on {covering.searchedOn}
                    </span>
                    <span className="block text-muted-foreground">{covering.searched}</span>
                  </>
                ) : (
                  <span className="block">
                    {[
                      triggerLabel(covering.trigger, covering.requestedBy),
                      covering.answeredAt ? `answered ${formatInstant(covering.answeredAt)}` : null,
                      covering.reference ? `reference ${covering.reference}` : null,
                    ]
                      .filter((part) => part)
                      .join(", ")}
                  </span>
                )}
                {covering.moreHits ? <span className="block">The provider had more hits than the 50 it returned.</span> : null}
              </Row>
            ) : null}
            {pending ? (
              <Row label="The screening that waits">
                <span className="block">Asked for {formatInstant(pending.requestedAt)}.</span>
                {pending.attempts > 0 && pending.lastFailure && pending.lastAttemptAt ? (
                  <span className="block">
                    Tried {pending.attempts} {pending.attempts === 1 ? "time" : "times"}, last on {formatInstant(pending.lastAttemptAt)}:{" "}
                    {failureLabel(pending.lastFailure)}. The platform tries again by itself.
                  </span>
                ) : null}
              </Row>
            ) : null}
          </dl>
          {screenable ? (
            <FormActions>
              {hasProvider && !pending ? (
                <Button type="button" variant="outline" size="sm" disabled={requesting.isLoading} onClick={() => void askAgain()}>
                  Ask again
                </Button>
              ) : null}
              <Link
                to={dueDiligenceRoute(customerId, `/parties/${party.id}/screenings/new`)}
                className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
              >
                Record your own search
              </Link>
            </FormActions>
          ) : (
            <p className="text-sm text-muted-foreground">Add the name and the date of birth to the record first.</p>
          )}
          {party.hits.length === 0 ? (
            <p className="text-sm text-muted-foreground">No hit.</p>
          ) : (
            <div className="flex flex-col gap-3">
              {party.hits.map((item) => (
                <HitCard key={item.id} customerId={customerId} hit={item} party={recordParty} partyName={name} refetch={refetch} />
              ))}
            </div>
          )}
        </CardContent>
      </Card>
    </Section>
  );
}

/** What the record holds of the party, beside the list entry: the page compares nothing (R8, point 8). */
function onTheRecord(party: Party | undefined) {
  if (!party) {
    return null;
  }
  const person = party.person ?? noPerson;
  const born = person.dateOfBirth ? `, born ${person.dateOfBirth}` : "";
  return `On the record: ${legalName(person)}${born}.`;
}

/** "The hits of a party": one card for each hit, as the read carries it. */
function HitCard({
  customerId,
  hit,
  party,
  partyName,
  refetch,
}: {
  customerId: string;
  hit: ScreeningHit;
  party: Party | undefined;
  partyName: string;
  refetch: () => unknown;
}) {
  const status = hitStatus(hit.status);
  return (
    <div data-hit={hit.id} className="flex flex-col gap-2 rounded-lg border p-3 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-medium">{hitKindLabel(hit.kind)}</span>
        <StatusBadge status={status.word} tone={status.tone} />
      </div>
      <div className="grid gap-x-6 gap-y-1 sm:grid-cols-2">
        <p className="min-w-0 break-words">
          <span className="block">List entry: {hit.name}</span>
          {hit.dateOfBirth ? <span className="block">born {hit.dateOfBirth}</span> : null}
          {hit.countryName ? <span className="block">{hit.countryName}</span> : null}
        </p>
        <p className="min-w-0 break-words text-muted-foreground">{onTheRecord(party)}</p>
      </div>
      <p className="break-words">List: {hit.listName}</p>
      {hit.detail ? <p className="break-words">{hit.detail}</p> : null}
      {hit.score !== null ? <p>Score {hit.score} of 100, as the provider gave it.</p> : null}
      <p>{hit.source === "OwnSearch" ? "From an own search" : "From the provider"}</p>
      <p className="text-muted-foreground">
        First seen {formatInstant(hit.firstSeenAt)}. Last seen {formatInstant(hit.lastSeenAt)}.
      </p>
      {hit.inLatestAnswer === false ? <p>The provider's latest answer no longer returns this entry.</p> : null}
      {hit.restriction ? (
        <p>
          This match set the restriction on the customer.{" "}
          <Link to={`${dueDiligenceRoute(customerId)}#restriction`} className={recordLinkClass}>
            Restriction
          </Link>
        </p>
      ) : null}
      {hit.actions && hit.actions.length > 0 ? (
        <ul className="flex flex-col gap-1 border-t pt-2">
          {hit.actions.map((action, index) => (
            <li key={index} className="break-words">
              {action.by
                ? `${hitActionLabel(action.action)} by ${action.by.name} on ${formatInstant(action.at)}`
                : `${hitActionLabel(action.action)} by the platform on ${formatInstant(action.at)}`}
              {action.note ? `: ${action.note}` : null}
            </li>
          ))}
        </ul>
      ) : null}
      <HitActions customerId={customerId} hit={hit} partyName={partyName} refetch={refetch} />
    </div>
  );
}

/** "All screenings": closed when the page opens; opening it reads the list (point 11). */
function AllScreenings({ customerId, record }: { customerId: string; record: DueDiligenceRecord }) {
  const [open, setOpen] = useState(false);
  const [page, setPage] = useState(1);
  const screenings = useGetScreeningsQuery({ customerId, page }, { skip: !open, ...fresh });
  return (
    <Section
      title="All screenings"
      actions={
        <Button type="button" variant="outline" size="sm" aria-expanded={open} onClick={() => setOpen(!open)}>
          {open ? "Hide all screenings" : "Show all screenings"}
        </Button>
      }
    >
      {!open ? null : screenings.isError ? (
        <Muted>The screenings could not be read.</Muted>
      ) : !screenings.data ? (
        <Muted>Loading…</Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Asked for</TableHead>
                    <TableHead>Party</TableHead>
                    <TableHead>Kind and trigger</TableHead>
                    <TableHead>Screened as</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead>Reference</TableHead>
                    <TableHead>Results</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {screenings.data.items.map((item) => (
                    <ScreeningRow key={item.id} item={item} record={record} />
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={page} pageSize={20} totalCount={screenings.data.totalCount} onPage={setPage} />
        </>
      )}
    </Section>
  );
}

/** A result as the answer carried it (R43). */
function resultText(result: ScreeningResult) {
  return [
    hitKindLabel(result.kind),
    result.name,
    result.dateOfBirth ? `born ${result.dateOfBirth}` : null,
    result.country,
    result.listName,
    result.detail,
    result.score !== null ? `score ${result.score}` : null,
  ]
    .filter((part) => part)
    .join(", ");
}

function ScreeningRow({ item, record }: { item: ScreeningItem; record: DueDiligenceRecord }) {
  const results = item.results ?? [];
  const own = item.kind === "OwnSearch";
  return (
    <Fragment>
      <TableRow>
        <TableCell>{own && item.searchedOn ? item.searchedOn : formatInstant(item.requestedAt)}</TableCell>
        <TableCell>{partyName(record, item.party)}</TableCell>
        <TableCell>
          {own ? screeningKindLabel(item.kind) : `${screeningKindLabel(item.kind)}, ${lower(triggerLabel(item.trigger, item.requestedBy))}`}
        </TableCell>
        <TableCell className="min-w-56 whitespace-normal">
          {screenedAs(item)}
          {item.coversParticulars ? null : ", for a name or a date of birth that was changed since"}
        </TableCell>
        <TableCell>{item.status === "Answered" && item.answeredAt ? `Answered ${formatInstant(item.answeredAt)}` : "Waiting"}</TableCell>
        <TableCell>{item.reference}</TableCell>
        <TableCell>
          {item.status !== "Answered" ? null : results.length === 0 ? "No hit" : results.length === 1 ? "1 hit" : `${results.length} hits`}
        </TableCell>
      </TableRow>
      {results.length > 0 ? (
        <TableRow>
          <TableCell colSpan={7} className="whitespace-normal">
            <ul className="flex flex-col gap-1 pl-4 text-xs">
              {results.map((result, index) => (
                <li key={index} className="break-words">
                  {resultText(result)}
                </li>
              ))}
            </ul>
          </TableCell>
        </TableRow>
      ) : null}
    </Fragment>
  );
}
