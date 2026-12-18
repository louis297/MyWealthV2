import { useState, type ReactNode } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  noPerson,
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useSaveDueDiligenceMutation,
  type DueDiligenceRecord,
  type EvidenceParty,
  type Party,
} from "@/features/dueDiligence/dueDiligenceApi";
import {
  partyKindLabel,
  partyMissingLabel,
  partyName,
  standingLines,
  underDueDiligenceLabel,
  unverifiedLabel,
} from "@/features/dueDiligence/dueDiligenceLabels";
import {
  ComparedNote,
  dueDiligenceRoute,
  EntityParticularsBlock,
  ParticularsBlock,
  partyRoute,
} from "@/features/dueDiligence/dueDiligenceParts";
import { RelianceMarks } from "@/features/dueDiligence/RelianceLines";
import { PartyEvidence } from "@/features/dueDiligence/PartyEvidence";
import { isConflict, problemsOf } from "@/features/dueDiligence/problems";
import { bodyFromRead, withoutParty } from "@/features/dueDiligence/recordWrite";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { cn } from "cn";

/** DB5: the reads are read again each time the page is opened. */
const fresh = { refetchOnMountOrArgChange: true } as const;

/** The name of the page and the line under it: the kind, and under due diligence, named only or former. */
function Title({ name, line, actions }: { name: string; line: string; actions?: ReactNode }) {
  return (
    <Section title={name} actions={actions}>
      <p className="text-sm text-muted-foreground">{line}</p>
    </Section>
  );
}

/** adviser-portal-due-diligence-entities "The page of a party": what it is to the customer. */
function Standing({ party, evidence }: { party: Party; evidence: EvidenceParty | undefined }) {
  const verification = { unverified: party.unverified ?? [], verifications: evidence?.verifications ?? [] };
  return (
    <Section title="What it is to the customer">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="What it is">
              {standingLines(party).map((line) => (
                <span key={line} className="block">
                  {line}
                </span>
              ))}
            </DetailItem>
            {party.actsOnBehalf ? (
              <DetailItem label="On what authority">
                <span className="block [word-break:normal] break-words">{party.authority ?? "Not provided"}</span>
                <ComparedNote particular="Authority" {...verification} now={{ text: party.authority }} />
              </DetailItem>
            ) : null}
            <DetailItem label="Note">
              <span className="block [word-break:normal] break-words">{party.note ?? "Not provided"}</span>
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

/** The lines of what the party lacks, or that nothing is missing. */
function StillToDo({ party }: { party: Party }) {
  const lines = [
    ...(party.missing ?? []).map((name) => `${partyMissingLabel(name)} is missing.`),
    ...(party.unverified ?? []).map((name) => `${unverifiedLabel(name)} is not verified.`),
  ];
  return (
    <Section title="Still to do">
      {lines.length === 0 ? (
        <Muted>Nothing is missing for this party.</Muted>
      ) : (
        <ul className="list-disc pl-5 text-sm">
          {lines.map((line) => (
            <li key={line}>{line}</li>
          ))}
        </ul>
      )}
    </Section>
  );
}

/**
 * The actions on a party while the current submission is in preparation: Edit, and Take out of the record, which sends
 * the whole document without the entry (adviser-portal-due-diligence-entities EN8).
 */
function Actions({ customerId, record, party }: { customerId: string; record: DueDiligenceRecord; party: Party }) {
  const navigate = useNavigate();
  const [save, saving] = useSaveDueDiligenceMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);

  async function takeOut() {
    const name = partyName(party);
    if (
      !window.confirm(
        `${name} leaves this record. Its documents, verifications, screenings and identity checks stay, under Former parties. A party with none of them is removed.`,
      )
    ) {
      return;
    }
    setMessages([]);
    setConflict(false);
    try {
      await save({ customerId, body: withoutParty(bodyFromRead(record), party.id) }).unwrap();
      void navigate(dueDiligenceRoute(customerId));
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
      } else {
        setMessages(problemsOf(error).general);
      }
    }
  }

  return (
    <div className="flex flex-col gap-2">
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      <div className="flex flex-wrap gap-2">
        <Link to={`${partyRoute(customerId, party.id)}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
          Edit
        </Link>
        <Button type="button" variant="outline" size="sm" disabled={saving.isLoading} onClick={() => void takeOut()}>
          Take out of the record
        </Button>
      </div>
    </div>
  );
}

/**
 * adviser-portal-due-diligence-entities "The page of a party": one related party of the current submission, or a
 * former party of the evidence read. The Customer party is drawn on the tab.
 */
export function PartyPage() {
  const { id = "", partyId = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  const record = useGetDueDiligenceQuery(id, { skip: !id, ...fresh });
  const evidence = useGetEvidenceQuery(id, { skip: !id, ...fresh });

  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }

  const party = record.data.parties.find((item) => item.id === partyId);
  const evidenceParty = evidence.data.parties.find((item) => item.id === partyId);
  if (party?.role === "Customer") {
    return <Navigate to={dueDiligenceRoute(id)} replace />;
  }

  if (!party) {
    if (!evidenceParty?.former) {
      return <Muted>Not found</Muted>;
    }
    return (
      <div className="flex flex-col gap-6">
        <Title name={evidenceParty.name ?? "Former party"} line={`${partyKindLabel(evidenceParty.kind)} · Former party`} />
        <Section title="Evidence">
          <PartyEvidence customerId={id} record={record.data} party={evidenceParty} provider={evidence.data.identityCheckProvider} forParty former />
        </Section>
      </div>
    );
  }

  const open = record.data.submission?.status === "InPreparation";
  const verification = { unverified: party.unverified ?? [], verifications: evidenceParty?.verifications ?? [] };
  const screening = party.kind === "Person" && holdsCompliancePermissions(me);
  return (
    <div className="flex flex-col gap-6">
      <Title
        name={partyName(party)}
        line={`${partyKindLabel(party.kind)} · ${underDueDiligenceLabel(party.underDueDiligence ?? false)}`}
        actions={open ? <Actions customerId={id} record={record.data} party={party} /> : null}
      />
      <Standing party={party} evidence={evidenceParty} />
      {party.entity ? (
        <EntityParticularsBlock entity={party.entity} verification={verification} after={<RelianceMarks party={party} />} />
      ) : (
        <ParticularsBlock person={party.person ?? noPerson} verification={verification} after={<RelianceMarks party={party} />} />
      )}
      <StillToDo party={party} />
      {screening ? (
        <p className="text-sm">
          The screening of this person is on the{" "}
          <Link to={dueDiligenceRoute(id, "/screening")} className={recordLinkClass}>
            Screening
          </Link>{" "}
          page.
        </p>
      ) : null}
      {evidenceParty ? (
        <Section title="Evidence">
          <PartyEvidence customerId={id} record={record.data} party={evidenceParty} provider={evidence.data.identityCheckProvider} forParty />
        </Section>
      ) : null}
    </div>
  );
}
