import { useState, type ReactNode } from "react";
import { Link, useLocation } from "react-router";
import { Messages, Muted, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useCancelIdentityCheckMutation,
  type DueDiligenceRecord,
  type EvidenceParty,
  type IdentityCheck,
  type IdentityCheckProvider,
  type IdentityCheckResult,
} from "@/features/dueDiligence/dueDiligenceApi";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { problemsOf } from "@/features/dueDiligence/problems";
import { cn } from "cn";
import { checkStatusLabel, documentTypeLabel, legalName, resultWord } from "@/features/dueDiligence/dueDiligenceLabels";
import { failureLabel } from "@/features/screening/screeningLabels";
import { formatInstant } from "@/shared/time/instant";

/** IC4: the sentences in the place of "Ask for a check", in the order they apply. */
export const noProviderSentence =
  "Your firm has no identity check provider. Record a check you made elsewhere as a verification by electronic check, with its source.";
export const nameAndBirthFirst = "Add the name and the date of birth to the record first.";
export const atMostTwentyChecks = "A party holds at most 20 identity checks.";

/** R10: a party holds at most 20 checks that are not cancelled. */
const maxChecks = 20;

/** The state a form of a check returns with, so that the page says when the answer comes. */
export type AskedState = { askedCheck?: boolean };

/**
 * Why "Ask for a check" is not offered for a person of the record, or `null` when it is: the first case that applies
 * (adviser-portal-due-diligence-identity-checks IC4).
 */
export function cannotAsk(
  provider: IdentityCheckProvider | null | undefined,
  person: { familyName: string | null; dateOfBirth: string | null } | undefined,
  checks: IdentityCheck[],
): string | null {
  if (!provider) {
    return noProviderSentence;
  }
  if (!person?.familyName || !person.dateOfBirth) {
    return nameAndBirthFirst;
  }
  if (checks.filter((check) => check.status !== "Cancelled").length >= maxChecks) {
    return atMostTwentyChecks;
  }
  return null;
}

/** R25: over the table, always. */
export const resultIsNotVerification =
  "A result says whether a source holds what it was sent. It is not a verification: a person of your firm reads the results and records what they verified.";

function times(count: number) {
  return `${count} ${count === 1 ? "time" : "times"}`;
}

/** "Checked": the name and the date of birth the check sent, and its document. */
export function documentLine(check: IdentityCheck, party: EvidenceParty): string {
  if (!check.document) {
    return "no document";
  }
  const type = documentTypeLabel(check.document.type);
  if (check.document.removed) {
    return `${type} (removed)`;
  }
  const held = party.documents.find((item) => item.id === check.document?.id);
  const country = held?.issuingCountryName ?? check.document.issuingCountry;
  return country ? `${type}, ${country}` : type;
}

function statusLine(check: IdentityCheck): string {
  if (check.cancelled) {
    return `Cancelled by ${check.cancelled.by.name} on ${formatInstant(check.cancelled.at)}`;
  }
  if (check.status === "Answered" && check.answeredAt) {
    return `Answered ${formatInstant(check.answeredAt)}${check.reference ? `, reference ${check.reference}` : ""}`;
  }
  return checkStatusLabel(check.status);
}

/** One result in words: "<source>: name <word>, date of birth <word>, document <word>". */
export function resultLine(result: IdentityCheckResult): string {
  return `${result.source}: name ${resultWord(result.name)}, date of birth ${resultWord(result.dateOfBirth)}, document ${resultWord(result.document)}`;
}

/** The lines under the row of a check (adviser-portal-due-diligence-identity-checks "Identity checks"). */
function CheckLines({ check }: { check: IdentityCheck }) {
  const lines: ReactNode[] = [];
  if (check.status === "Answered") {
    if (check.results.length === 0) {
      lines.push(<span key="none" className="block">No source had anything to say.</span>);
    }
    check.results.forEach((result, index) => {
      lines.push(
        <span key={`result-${index}`} className="block">
          <span className="block">
            {resultLine(result)}
          </span>
          {result.detail ? <span className="block text-xs text-muted-foreground">{result.detail}</span> : null}
        </span>,
      );
    });
  }
  if (check.status === "Pending" && check.attempts > 0 && check.lastFailure && check.lastAttemptAt) {
    lines.push(
      <span key="failure" className="block">
        {`Tried ${times(check.attempts)}, last on ${formatInstant(check.lastAttemptAt)}: ${failureLabel(check.lastFailure)}. The platform tries again by itself.`}
      </span>,
    );
  }
  if (check.cancelled && check.attempts > 0) {
    lines.push(
      <span key="cancelled" className="block">
        {`It was tried ${times(check.attempts)} before it was cancelled. The provider may hold the details.`}
      </span>,
    );
  }
  if (!check.matchesParticulars) {
    lines.push(
      <span key="stale" className="block">
        For a name or a date of birth that was changed since. A verification cannot rest on it.
      </span>,
    );
  }
  if (check.inEvidence) {
    lines.push(
      <span key="evidence" className="block">
        A verification rests on this check.
      </span>,
    );
  }
  lines.push(
    <span key="consent" className="block text-muted-foreground">
      {`Consent: ${check.consent.how}, given on ${check.consent.givenOn}.`}
    </span>,
  );
  return <div className="flex flex-col gap-1 text-sm">{lines}</div>;
}

/**
 * adviser-portal-due-diligence-identity-checks "Identity checks, in the evidence of a person": a table of the checks of
 * a party of the kind `Person`, oldest first as the read gives them, with "Ask for a check" over it and "Cancel" on a
 * check that waits. A `former` party has its checks and no button. A check may be asked for and cancelled while the
 * record is submitted ("Found while writing").
 */
export function IdentityChecksSection({
  customerId,
  record,
  party,
  provider,
  forParty = false,
  former = false,
}: {
  customerId: string;
  record: DueDiligenceRecord;
  party: EvidenceParty;
  provider: IdentityCheckProvider | null | undefined;
  forParty?: boolean;
  former?: boolean;
}) {
  const location = useLocation();
  const asked = (location.state as AskedState | null)?.askedCheck === true;
  const [cancel] = useCancelIdentityCheckMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const checks = party.identityChecks ?? [];
  const person = record.parties.find((item) => item.id === party.id)?.person;

  async function onCancel(check: IdentityCheck) {
    if (!window.confirm("The check is sent no more. If it was already tried, the provider may hold the details.")) {
      return;
    }
    setMessages([]);
    try {
      await cancel({ customerId, checkId: check.id }).unwrap();
    } catch (error: unknown) {
      // errors.Status: it was answered in between; the call's tags read the evidence again.
      setMessages(problemsOf(error).general);
    }
  }

  let actions: ReactNode = null;
  if (!former) {
    const reason = cannotAsk(provider, person, checks);
    actions = reason ? (
      <span className="text-sm text-muted-foreground">{reason}</span>
    ) : (
      <Link
        to={dueDiligenceRoute(customerId, forParty ? `/identity-checks/new?party=${party.id}` : "/identity-checks/new")}
        className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
      >
        Ask for a check
      </Link>
    );
  }
  return (
    <Section title="Identity checks" actions={actions}>
      <Messages messages={messages} />
      <Muted>{resultIsNotVerification}</Muted>
      {checks.length === 0 ? (
        <Muted>No identity check.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Asked</TableHead>
                  <TableHead>Checked</TableHead>
                  <TableHead>Sent to</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>
                    <span className="sr-only">Actions</span>
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {checks.flatMap((check) => [
                  <TableRow key={check.id}>
                    <TableCell>
                      <span className="block">{formatInstant(check.requestedAt)}</span>
                      <span className="block text-xs text-muted-foreground">{check.requestedBy.name}</span>
                    </TableCell>
                    <TableCell className="min-w-56 whitespace-normal">
                      <span className="block">{`${legalName(check.checked)}, born ${check.checked.dateOfBirth}`}</span>
                      <span className="block text-xs text-muted-foreground">{documentLine(check, party)}</span>
                    </TableCell>
                    <TableCell className="min-w-48 whitespace-normal">{`${check.connection}, which holds it in ${check.countryName}`}</TableCell>
                    <TableCell className="min-w-48 whitespace-normal">{statusLine(check)}</TableCell>
                    <TableCell>
                      {check.status === "Pending" && !former ? (
                        <Button type="button" variant="outline" size="sm" onClick={() => void onCancel(check)}>
                          Cancel
                        </Button>
                      ) : null}
                    </TableCell>
                  </TableRow>,
                  <TableRow key={`${check.id}-lines`}>
                    <TableCell colSpan={5} className="whitespace-normal">
                      <CheckLines check={check} />
                    </TableCell>
                  </TableRow>,
                ])}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      {asked ? <Muted>The answer comes within a few minutes. Open this page again to see it.</Muted> : null}
    </Section>
  );
}
